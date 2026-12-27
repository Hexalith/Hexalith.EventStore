#!/usr/bin/env python3
"""Manifest-governed public-surface compatibility engine for Hexalith.EventStore.

Strictly Python standard library only (zero third-party dependencies).
Covers all 14 release packages in ``tools/release-packages.json``, all six NFR12
public-surface families, signed ``v8.0.0`` baseline generation and comparison,
SemVer / deprecation / breaking-change proposal enforcement, and AC4
pre-implementation Dapr/Platform ownership classification guards.
"""

from __future__ import annotations

import argparse
from dataclasses import dataclass
import fnmatch
import hashlib
import importlib.util
import json
import pathlib
import re
import subprocess
import sys
import tarfile
import tempfile
import xml.etree.ElementTree as ET
import zipfile
from typing import Any

from release_package_contract import (
    DOTNET_TOOL_PACKAGE_TYPE,
    TOOL_PACKAGE_IDS,
    ManifestPackage,
    load_release_manifest,
    read_package_metadata,
)


ROOT = pathlib.Path(__file__).resolve().parents[1]
BASELINE_VERSION = "8.0.0"
BASELINE_TAG = f"v{BASELINE_VERSION}"
BASELINE_COMMIT = "2ecaf16cdea445be8310d0a1666528f8ddfd50a5"
EXPECTED_PACKAGE_COUNT = 14
GENERATOR_PACKAGE_ID = "Hexalith.EventStore.RestApi.Generators"
TOOL_PACKAGE_ID = "Hexalith.EventStore.Admin.Cli"

INVENTORY_RELATIVE_PATH = pathlib.Path("docs/architecture/public-surface-compatibility-inventory.json")
BASELINES_RELATIVE_DIR = pathlib.Path("docs/architecture/compatibility-baselines")
AC4_CLASSIFICATION_RELATIVE_PATH = pathlib.Path("docs/architecture/dapr-platform-compatibility-classification.json")
PROPOSAL_REGISTRY_RELATIVE_PATH = pathlib.Path("docs/architecture/breaking-change-proposals/registry.json")

REQUIRED_SURFACE_FAMILIES = (
    "dotnet-api",
    "rest-generator-and-http",
    "http-endpoints",
    "wire-envelopes",
    "dapr-signalr-cloudevents",
    "nuget-packages",
)

FORBIDDEN_AC4_MIGRATION_PATTERNS = frozenset(
    {
        "provider-dependent-shim",
        "fabricated-legacy-metadata",
        "silent-endpoint-reinterpretation",
        "forced-package-or-catalog-update",
        "broadened-actor-state-grant",
    }
)

FORBIDDEN_WAIVER_KEYS = frozenset(
    {
        "waives_inventory",
        "waives_migration",
        "waives_evidence",
        "waive_inventory",
        "waive_migration",
        "waive_evidence",
        "skip_consumer_probes",
        "skip_inventory",
    }
)

STANDARD_PROTOCOL_HEADERS = (
    "ETag",
    "Idempotency-Key",
    "If-None-Match",
    "Location",
    "Retry-After",
    "X-Correlation-ID",
    "dapr-api-token",
)

HEADER_SCAN_DIRS = (
    "src/Hexalith.EventStore",
    "src/Hexalith.EventStore.Contracts",
    "src/Hexalith.EventStore.RestApi.Generators",
    "src/Hexalith.EventStore.ServiceDefaults",
    "src/Hexalith.EventStore.Client",
    "src/Hexalith.EventStore.Server",
)

PROBLEM_SCAN_DIRS = (
    "src/Hexalith.EventStore",
    "src/Hexalith.EventStore.Admin.Server",
    "src/Hexalith.EventStore.Contracts",
)

WIRE_TYPE_SPECS: tuple[tuple[str, str, str], ...] = (
    ("wire:envelope:CommandEnvelope", "src/Hexalith.EventStore.Contracts/Commands/CommandEnvelope.cs", "CommandEnvelope"),
    ("wire:envelope:EventEnvelope", "src/Hexalith.EventStore.Contracts/Events/EventEnvelope.cs", "EventEnvelope"),
    ("wire:envelope:EventMetadata", "src/Hexalith.EventStore.Contracts/Events/EventMetadata.cs", "EventMetadata"),
    ("wire:envelope:ServerEventEnvelope", "src/Hexalith.EventStore.Server/Events/EventEnvelope.cs", "EventEnvelope"),
    ("wire:envelope:AggregateMetadata", "src/Hexalith.EventStore.Server/Events/AggregateMetadata.cs", "AggregateMetadata"),
    ("wire:envelope:QueryEnvelope", "src/Hexalith.EventStore.Contracts/Queries/QueryEnvelope.cs", "QueryEnvelope"),
    ("wire:envelope:DomainResult", "src/Hexalith.EventStore.Contracts/Results/DomainResult.cs", "DomainResult"),
    ("wire:envelope:DomainServiceWireEvent", "src/Hexalith.EventStore.Contracts/Results/DomainServiceWireEvent.cs", "DomainServiceWireEvent"),
    ("wire:envelope:DomainServiceWireResult", "src/Hexalith.EventStore.Contracts/Results/DomainServiceWireResult.cs", "DomainServiceWireResult"),
    ("wire:envelope:SubmitCommandRequest", "src/Hexalith.EventStore.Contracts/Commands/SubmitCommandRequest.cs", "SubmitCommandRequest"),
    ("wire:envelope:SubmitCommandResponse", "src/Hexalith.EventStore.Contracts/Commands/SubmitCommandResponse.cs", "SubmitCommandResponse"),
    ("wire:envelope:CommandStatusQueryResponse", "src/Hexalith.EventStore.Contracts/Commands/CommandStatusQueryResponse.cs", "CommandStatusQueryResponse"),
    ("wire:envelope:SubmitQueryRequest", "src/Hexalith.EventStore.Contracts/Queries/SubmitQueryRequest.cs", "SubmitQueryRequest"),
    ("wire:envelope:SubmitQueryResponse", "src/Hexalith.EventStore.Contracts/Queries/SubmitQueryResponse.cs", "SubmitQueryResponse"),
    ("wire:envelope:ProjectionChangedNotification", "src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedNotification.cs", "ProjectionChangedNotification"),
    ("wire:envelope:DaprActorInstanceState", "src/Hexalith.EventStore.Admin.Abstractions/Models/Dapr/DaprActorInstanceState.cs", "DaprActorInstanceState"),
    ("wire:envelope:DaprActorLookupStatus", "src/Hexalith.EventStore.Admin.Abstractions/Models/Dapr/DaprActorLookupStatus.cs", "DaprActorLookupStatus"),
    ("wire:envelope:DaprActorStateEntry", "src/Hexalith.EventStore.Admin.Abstractions/Models/Dapr/DaprActorStateEntry.cs", "DaprActorStateEntry"),
    ("wire:fr37:StreamReadRequest", "src/Hexalith.EventStore.Contracts/Streams/StreamReadRequest.cs", "StreamReadRequest"),
    ("wire:fr37:StreamReadPage", "src/Hexalith.EventStore.Contracts/Streams/StreamReadPage.cs", "StreamReadPage"),
    ("wire:fr37:StreamReadEvent", "src/Hexalith.EventStore.Contracts/Streams/StreamReadEvent.cs", "StreamReadEvent"),
    ("wire:fr37:StreamReadMetadata", "src/Hexalith.EventStore.Contracts/Streams/StreamReadMetadata.cs", "StreamReadMetadata"),
)

_SEMVER_RE = re.compile(
    r"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)"
    r"(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?"
    r"(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$"
)
_GITHUB_PR_RE = re.compile(r"^https://github\.com/[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+/pull/[1-9][0-9]*$")
_TFM_ATTR_RE = re.compile(rb"\.(NETStandard|NETCoreApp),Version=v([0-9]+\.[0-9]+)")


@dataclass(frozen=True)
class SemVer:
    """Parsed semantic version."""

    major: int
    minor: int
    patch: int
    prerelease: str | None = None

    @classmethod
    def parse(cls, value: str) -> SemVer:
        match = _SEMVER_RE.fullmatch(value.strip())
        if match is None:
            raise ValueError(f"Invalid semantic version: {value!r}")
        return cls(
            int(match.group(1)),
            int(match.group(2)),
            int(match.group(3)),
            match.group(4),
        )


def require_supported_version(version: str) -> None:
    """Reject versions below the supported stable release before any comparison."""
    candidate = SemVer.parse(version)
    baseline = SemVer.parse(BASELINE_VERSION)
    core = (candidate.major, candidate.minor, candidate.patch)
    minimum = (baseline.major, baseline.minor, baseline.patch)
    if core < minimum or (core == minimum and candidate.prerelease is not None):
        raise ValueError(f"EventStore {version} is below the compatibility floor {BASELINE_VERSION}.")


@dataclass(frozen=True)
class CompatibilityChange:
    """Single detected public-surface change."""

    surface_id: str
    classification: str  # "additive", "breaking", "deprecation"
    detail: str


def _sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _load_json(path: pathlib.Path) -> Any:
    if not path.is_file():
        raise FileNotFoundError(f"Required compatibility artifact does not exist: {path}")
    return json.loads(path.read_text(encoding="utf-8"))


def _write_json(path: pathlib.Path, data: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, sort_keys=True) + "\n", encoding="utf-8")


# ---------------------------------------------------------------------------
# Balanced-delimiter C# parsing helpers
# ---------------------------------------------------------------------------


def strip_csharp_comments(text: str) -> str:
    """Strip C# line and block comments while preserving string/char literals."""

    out: list[str] = []
    i = 0
    n = len(text)
    while i < n:
        ch = text[i]
        # Raw string literal """..."""
        if ch == '"' and i + 2 < n and text[i : i + 3] == '"""':
            q = i
            while q < n and text[q] == '"':
                q += 1
            quote_count = q - i
            out.append(text[i:q])
            i = q
            delim = '"' * quote_count
            end = text.find(delim, i)
            if end == -1:
                out.append(text[i:])
                break
            out.append(text[i : end + quote_count])
            i = end + quote_count
            continue
        # Verbatim string @"..."
        if ch == "@" and i + 1 < n and text[i + 1] == '"':
            out.append('@"')
            i += 2
            while i < n:
                if text[i] == '"':
                    out.append('"')
                    i += 1
                    if i < n and text[i] == '"':
                        out.append('"')
                        i += 1
                        continue
                    break
                out.append(text[i])
                i += 1
            continue
        # Regular string "..."
        if ch == '"':
            out.append('"')
            i += 1
            while i < n:
                out.append(text[i])
                if text[i] == "\\" and i + 1 < n:
                    out.append(text[i + 1])
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        # Char literal '...'
        if ch == "'":
            out.append("'")
            i += 1
            while i < n:
                out.append(text[i])
                if text[i] == "\\" and i + 1 < n:
                    out.append(text[i + 1])
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            continue
        # Line comment
        if ch == "/" and i + 1 < n and text[i + 1] == "/":
            end = text.find("\n", i)
            if end == -1:
                break
            out.append("\n")
            i = end + 1
            continue
        # Block comment
        if ch == "/" and i + 1 < n and text[i + 1] == "*":
            end = text.find("*/", i + 2)
            if end == -1:
                break
            out.append(" " * (end + 2 - i))
            i = end + 2
            continue
        out.append(ch)
        i += 1
    return "".join(out)


def find_matching_delimiter(text: str, start: int, open_ch: str, close_ch: str) -> int:
    """Return index of the matching closing delimiter starting at ``start``."""

    if start >= len(text) or text[start] != open_ch:
        raise ValueError(f"Expected {open_ch!r} at index {start}")
    depth = 0
    i = start
    n = len(text)
    while i < n:
        ch = text[i]
        if ch == '"':
            i += 1
            while i < n:
                if text[i] == "\\" and i + 1 < n:
                    i += 2
                    continue
                if text[i] == '"':
                    break
                i += 1
            i += 1
            continue
        if ch == "'":
            i += 1
            while i < n:
                if text[i] == "\\" and i + 1 < n:
                    i += 2
                    continue
                if text[i] == "'":
                    break
                i += 1
            i += 1
            continue
        if ch == open_ch:
            depth += 1
        elif ch == close_ch:
            depth -= 1
            if depth == 0:
                return i
        i += 1
    raise ValueError(f"Unclosed delimiter {open_ch!r} starting at {start}")


def split_top_level(text: str, separator: str = ",") -> list[str]:
    """Split ``text`` by ``separator`` at nesting depth 0 across (), <>, [], {}."""

    parts: list[str] = []
    current: list[str] = []
    paren = angle = bracket = brace = 0
    i = 0
    n = len(text)
    while i < n:
        ch = text[i]
        if ch == '"':
            current.append(ch)
            i += 1
            while i < n:
                current.append(text[i])
                if text[i] == "\\" and i + 1 < n:
                    current.append(text[i + 1])
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch == "'":
            current.append(ch)
            i += 1
            while i < n:
                current.append(text[i])
                if text[i] == "\\" and i + 1 < n:
                    current.append(text[i + 1])
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            continue
        if ch == "(":
            paren += 1
        elif ch == ")":
            paren = max(0, paren - 1)
        elif ch == "<":
            angle += 1
        elif ch == ">":
            angle = max(0, angle - 1)
        elif ch == "[":
            bracket += 1
        elif ch == "]":
            bracket = max(0, bracket - 1)
        elif ch == "{":
            brace += 1
        elif ch == "}":
            brace = max(0, brace - 1)
        elif ch == separator and paren == 0 and angle == 0 and bracket == 0 and brace == 0:
            part = "".join(current).strip()
            if part:
                parts.append(part)
            current = []
            i += 1
            continue
        current.append(ch)
        i += 1
    tail = "".join(current).strip()
    if tail:
        parts.append(tail)
    return parts


def strip_leading_attributes(text: str) -> str:
    """Strip leading C# ``[...]`` attributes from a parameter or declaration."""

    remaining = text.strip()
    while remaining.startswith("["):
        end = find_matching_delimiter(remaining, 0, "[", "]")
        remaining = remaining[end + 1 :].strip()
    return remaining


def _normalize_whitespace(text: str) -> str:
    return re.sub(r"\s+", " ", text).strip()


def _normalize_tfm(raw_tfm: str) -> str:
    value = raw_tfm.strip()
    if not value:
        return ""
    lower = value.casefold()
    if lower.startswith(".netstandard"):
        ver = value[len(".NETStandard") :].lstrip("vV")
        return f"netstandard{ver}"
    if lower.startswith(".netcoreapp"):
        ver = value[len(".NETCoreApp") :].lstrip("vV")
        return f"net{ver}"
    return value


def _detect_tfm_from_dll_bytes(dll_bytes: bytes) -> str | None:
    match = _TFM_ATTR_RE.search(dll_bytes)
    if match is None:
        return None
    kind = match.group(1).decode("ascii")
    ver = match.group(2).decode("ascii")
    if kind == "NETStandard":
        return f"netstandard{ver}"
    return f"net{ver}"


# ---------------------------------------------------------------------------
# Project source-file resolution (including linked <Compile Include="...">)
# ---------------------------------------------------------------------------


def _expand_msbuild_glob(base_dir: pathlib.Path, pattern: str) -> list[pathlib.Path]:
    normalized = pattern.replace("\\", "/")
    if "**" in normalized:
        prefix, rest = normalized.split("**", 1)
        root_dir = (base_dir / prefix).resolve()
        if not root_dir.exists():
            return []
        suffix = rest.lstrip("/")
        if not suffix:
            return [p.resolve() for p in root_dir.rglob("*") if p.is_file()]
        return [p.resolve() for p in root_dir.rglob(suffix) if p.is_file()]
    if "*" in normalized or "?" in normalized:
        parent_str, _, file_pat = normalized.rpartition("/")
        search_dir = (base_dir / parent_str).resolve() if parent_str else base_dir.resolve()
        if not search_dir.exists():
            return []
        return [p.resolve() for p in search_dir.glob(file_pat) if p.is_file()]
    candidate = (base_dir / normalized).resolve()
    return [candidate] if candidate.is_file() else []


def resolve_project_csharp_files(project_path: pathlib.Path, repo_root: pathlib.Path) -> list[pathlib.Path]:
    """Return all C# files compiled by ``project_path``, including linked <Compile Include>."""

    project_dir = project_path.parent.resolve()
    files: set[pathlib.Path] = {
        p.resolve()
        for p in project_dir.rglob("*.cs")
        if "obj" not in p.relative_to(project_dir).parts
        and "bin" not in p.relative_to(project_dir).parts
    }

    tree = ET.parse(project_path)
    for compile_elem in tree.getroot().iter("Compile"):
        include_attr = (compile_elem.attrib.get("Include") or "").strip()
        if not include_attr or "$" in include_attr:
            continue
        exclude_attr = (compile_elem.attrib.get("Exclude") or "").strip()
        exclude_patterns = [
            item.strip().replace("\\", "/")
            for item in exclude_attr.split(";")
            if item.strip()
        ]
        for inc in [item.strip() for item in include_attr.split(";") if item.strip()]:
            for candidate in _expand_msbuild_glob(project_dir, inc):
                if candidate.suffix.casefold() != ".cs":
                    continue
                try:
                    rel_parts = candidate.relative_to(repo_root.resolve()).parts
                except ValueError:
                    continue
                if "obj" in rel_parts or "bin" in rel_parts:
                    continue
                excluded = False
                for ex in exclude_patterns:
                    ex_target = (project_dir / ex.replace("**", "*")).as_posix()
                    if ex.endswith("/**"):
                        ex_dir = (project_dir / ex[:-3]).resolve()
                        try:
                            candidate.relative_to(ex_dir)
                            excluded = True
                            break
                        except ValueError:
                            pass
                    else:
                        ex_resolved = (project_dir / ex).resolve()
                        if candidate == ex_resolved or fnmatch.fnmatch(candidate.as_posix(), ex_target):
                            excluded = True
                            break
                if not excluded:
                    files.add(candidate)

    return sorted(files)


# ---------------------------------------------------------------------------
# Surface Extractor 1: NuGet Packages (Family 6)
# ---------------------------------------------------------------------------


def _default_tfm_from_directory_build_props(repo_root: pathlib.Path) -> str:
    props_path = repo_root / "Directory.Build.props"
    if not props_path.is_file():
        return "net11.0"
    tree = ET.parse(props_path)
    for elem in tree.getroot().iter("TargetFramework"):
        if elem.text and elem.text.strip():
            return _normalize_tfm(elem.text)
    return "net11.0"


def _extract_archive_asset_prefixes(archive: zipfile.ZipFile) -> list[str]:
    prefixes: set[str] = set()
    for raw_name in archive.namelist():
        name = raw_name.replace("\\", "/")
        parts = name.split("/")
        if len(parts) >= 3 and parts[0] == "lib":
            prefixes.add(f"lib/{parts[1]}/")
        elif len(parts) >= 4 and parts[0] == "analyzers":
            prefixes.add(f"analyzers/{parts[1]}/{parts[2]}/")
        elif len(parts) >= 2 and parts[0] == "buildTransitive":
            prefixes.add("buildTransitive/")
        elif len(parts) >= 4 and parts[0] == "tools":
            # Preserve exact tools/<tfm>/<rid>/ without lossy normalization to any.
            prefixes.add(f"tools/{parts[1]}/{parts[2]}/")
    return sorted(prefixes)


def _extract_archive_tfms(archive: zipfile.ZipFile, metadata_groups: tuple[str | None, ...]) -> list[str]:
    tfms: set[str] = set()
    for group in metadata_groups:
        if group:
            tfms.add(_normalize_tfm(group))
    for raw_name in archive.namelist():
        name = raw_name.replace("\\", "/")
        parts = name.split("/")
        if len(parts) >= 3 and parts[0] == "lib" and parts[1]:
            tfms.add(_normalize_tfm(parts[1]))
        elif len(parts) >= 4 and parts[0] == "tools" and parts[1]:
            tfms.add(_normalize_tfm(parts[1]))
    if not tfms:
        for raw_name in archive.namelist():
            name = raw_name.replace("\\", "/")
            if name.startswith("analyzers/") and name.casefold().endswith(".dll"):
                detected = _detect_tfm_from_dll_bytes(archive.read(raw_name))
                if detected:
                    tfms.add(detected)
    return sorted(t for t in tfms if t)


def extract_nuget_packages(
    repo_root: pathlib.Path,
    package_directory: pathlib.Path | None = None,
    *,
    expected_version: str | None = None,
) -> dict[str, dict[str, Any]]:
    """Extract NuGet package contracts for all 14 manifest packages.

    In ``package_directory`` mode, reads actual ``.nupkg`` archives (failing closed
    on missing or unexpected extra archives), real TFMs, real package types,
    exact asset prefixes (preserving ``tools/<tfm>/<rid>/``), and ALL direct
    dependencies (including third-party such as ``StackExchange.Redis``,
    ``MediatR``, ``Dapr.*``).
    """

    manifest = load_release_manifest(repo_root / "tools/release-packages.json", repo_root)
    if len(manifest) != EXPECTED_PACKAGE_COUNT:
        raise ValueError(
            f"Expected exactly {EXPECTED_PACKAGE_COUNT} manifest packages, found {len(manifest)}."
        )

    if package_directory is not None:
        pkg_dir = package_directory.resolve()
        if not pkg_dir.is_dir():
            raise FileNotFoundError(f"Package directory does not exist: {pkg_dir}")
        manifest_by_key = {pkg.package_id.casefold(): pkg for pkg in manifest}
        nupkgs = sorted(
            p for p in pkg_dir.iterdir() if p.is_file() and p.suffix.casefold() == ".nupkg"
        )
        found_by_key: dict[str, pathlib.Path] = {}
        surfaces: dict[str, dict[str, Any]] = {}
        for nupkg in nupkgs:
            meta = read_package_metadata(nupkg)
            require_supported_version(meta.version)
            if expected_version is not None and meta.version != expected_version:
                raise ValueError(f"{meta.package_id} version {meta.version} does not match expected {expected_version}.")
            key = meta.package_id.casefold()
            if key in found_by_key:
                raise ValueError(
                    f"Duplicate .nupkg archive for {meta.package_id}: {found_by_key[key].name}, {nupkg.name}"
                )
            if key not in manifest_by_key:
                raise ValueError(
                    f"Unexpected non-manifest .nupkg archive in package directory: {nupkg.name} ({meta.package_id})"
                )
            found_by_key[key] = nupkg
            with zipfile.ZipFile(nupkg, "r") as archive:
                tfms = _extract_archive_tfms(archive, meta.dependency_groups)
                asset_prefixes = _extract_archive_asset_prefixes(archive)
            if not tfms:
                raise ValueError(f"Could not determine real target framework from {nupkg.name}")
            deps = sorted({dep.package_id for dep in meta.dependencies})
            surfaces[f"nuget:{meta.package_id}"] = {
                "package_id": meta.package_id,
                "target_frameworks": tfms,
                "package_types": sorted(meta.package_types),
                "asset_prefixes": asset_prefixes,
                "dependencies": deps,
            }
        missing = sorted(
            pkg.package_id for k, pkg in manifest_by_key.items() if k not in found_by_key
        )
        if missing:
            raise ValueError(
                "Package directory is missing manifest packages: " + ", ".join(missing)
            )
        return dict(sorted(surfaces.items()))

    # Source mode (e.g. git archive v8.0.0 or working tree without packed archives)
    default_tfm = _default_tfm_from_directory_build_props(repo_root)
    ids_by_project = {pkg.project_path.resolve(): pkg.package_id for pkg in manifest}
    surfaces = {}
    for pkg in manifest:
        root_elem = ET.parse(pkg.project_path).getroot()
        tfm_elems = [e.text.strip() for e in root_elem.iter("TargetFramework") if e.text and e.text.strip()]
        tfm = _normalize_tfm(tfm_elems[-1]) if tfm_elems else default_tfm
        pack_as_tool = any(
            (e.text or "").strip().casefold() == "true" for e in root_elem.iter("PackAsTool")
        )
        include_build_output = not any(
            (e.text or "").strip().casefold() == "false"
            for e in root_elem.iter("IncludeBuildOutput")
        )
        suppress_deps = any(
            (e.text or "").strip().casefold() == "true"
            for e in root_elem.iter("SuppressDependenciesWhenPacking")
        )
        package_types = [DOTNET_TOOL_PACKAGE_TYPE] if pack_as_tool else []
        if pack_as_tool:
            asset_prefixes = sorted(["buildTransitive/", f"tools/{tfm}/any/"])
        elif not include_build_output:
            asset_prefixes = sorted(["analyzers/dotnet/cs/", "buildTransitive/"])
        else:
            asset_prefixes = sorted(["buildTransitive/", f"lib/{tfm}/"])

        deps: set[str] = set()
        if not pack_as_tool and not suppress_deps:
            for pref in root_elem.iter("PackageReference"):
                include = (pref.attrib.get("Include") or "").strip()
                if not include:
                    continue
                private_assets = (pref.attrib.get("PrivateAssets") or "").strip().casefold()
                child_pa = next(
                    ((c.text or "").strip().casefold() for c in pref if c.tag == "PrivateAssets"),
                    "",
                )
                if private_assets == "all" or child_pa == "all":
                    continue
                cond = (pref.attrib.get("Condition") or "").strip()
                if "== 'true'" in cond and "FromSource" in cond:
                    continue
                deps.add(include)
            for projref in root_elem.iter("ProjectReference"):
                include = (projref.attrib.get("Include") or "").strip()
                if not include or "$" in include:
                    continue
                ref_out = (projref.attrib.get("ReferenceOutputAssembly") or "").strip().casefold()
                private_assets = (projref.attrib.get("PrivateAssets") or "").strip().casefold()
                if ref_out == "false" or private_assets == "all":
                    continue
                resolved = (pkg.project_path.parent / include.replace("\\", "/")).resolve()
                dep_id = ids_by_project.get(resolved)
                if dep_id is not None:
                    deps.add(dep_id)

        surfaces[f"nuget:{pkg.package_id}"] = {
            "package_id": pkg.package_id,
            "target_frameworks": [tfm],
            "package_types": package_types,
            "asset_prefixes": asset_prefixes,
            "dependencies": sorted(deps),
        }

    return dict(sorted(surfaces.items()))


# ---------------------------------------------------------------------------
# Surface Extractor 2: REST Generator (Family 2)
# ---------------------------------------------------------------------------


def _extract_enum_members(clean_text: str, enum_name: str) -> list[dict[str, Any]]:
    match = re.search(rf"\bpublic\s+enum\s+{re.escape(enum_name)}\b[^{{]*\{{", clean_text)
    if match is None:
        return []
    brace_start = clean_text.index("{", match.start())
    brace_end = find_matching_delimiter(clean_text, brace_start, "{", "}")
    body = clean_text[brace_start + 1 : brace_end]
    members: list[dict[str, Any]] = []
    next_ordinal = 0
    for item in split_top_level(body, ","):
        cleaned = strip_leading_attributes(item).strip()
        if not cleaned:
            continue
        if "=" in cleaned:
            name_part, val_part = cleaned.split("=", 1)
            name = name_part.strip()
            raw_val = val_part.strip()
            try:
                ordinal = int(raw_val.replace("_", ""), 0)
            except ValueError:
                ordinal = next_ordinal
            next_ordinal = ordinal + 1
        else:
            name = cleaned
            ordinal = next_ordinal
            next_ordinal += 1
        members.append({"name": name, "value": ordinal})
    return members


def _extract_public_properties(body: str) -> list[dict[str, Any]]:
    props: list[dict[str, Any]] = []
    # Match public properties (auto-properties, get/init/set, or expression-bodied)
    pattern = re.compile(
        r"\bpublic\s+(?:(?:required|virtual|override|new|sealed|static|readonly)\s+)*"
        r"(?P<type>[A-Za-z_][\w.<>, ?\[\]]+?)\s+"
        r"(?P<name>[A-Za-z_]\w*)\s*(?:\{|=>)"
    )
    for match in pattern.finditer(body):
        raw_type = _normalize_whitespace(match.group("type"))
        name = match.group("name")
        # Skip method/class/record/struct/enum/interface/const/delegate false matches
        if any(
            kw in raw_type.split()
            for kw in ("class", "record", "struct", "interface", "enum", "const", "delegate", "void", "event", "operator")
        ):
            continue
        if "(" in raw_type:
            continue
        props.append({"name": name, "type": raw_type})
    # Deduplicate while preserving order
    seen: set[str] = set()
    unique: list[dict[str, Any]] = []
    for p in props:
        if p["name"] not in seen:
            seen.add(p["name"])
            unique.append(p)
    return unique


def extract_rest_generator(repo_root: pathlib.Path) -> dict[str, Any]:
    """Extract REST generator attributes, enums, diagnostics, SDK floor, and Story 2.15 contract."""

    rest_dir = repo_root / "src/Hexalith.EventStore.Contracts/Rest"
    attributes: dict[str, Any] = {}
    enums: dict[str, Any] = {}
    for cs_path in sorted(rest_dir.glob("*.cs")):
        clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8"))
        enum_match = re.search(r"\bpublic\s+enum\s+(\w+)\b", clean)
        if enum_match:
            enum_name = enum_match.group(1)
            enums[enum_name] = _extract_enum_members(clean, enum_name)
            continue
        class_match = re.search(r"\bpublic\s+(?:sealed\s+)?class\s+(\w+Attribute)\b", clean)
        if class_match:
            attr_name = class_match.group(1)
            ctors: list[str] = []
            # Support C# 12 primary constructors: `public sealed class FooAttribute(...)`
            pos = class_match.end()
            while pos < len(clean) and clean[pos].isspace():
                pos += 1
            if pos < len(clean) and clean[pos] == "(":
                p_end = find_matching_delimiter(clean, pos, "(", ")")
                ctors.append(_normalize_whitespace(clean[pos + 1 : p_end]))
                pos = p_end + 1
            brace_start = clean.find("{", pos)
            body = ""
            if brace_start != -1:
                brace_end = find_matching_delimiter(clean, brace_start, "{", "}")
                body = clean[brace_start + 1 : brace_end]
            for ctor_m in re.finditer(rf"\bpublic\s+{re.escape(attr_name)}\s*\(", body):
                p_start = body.index("(", ctor_m.start())
                p_end = find_matching_delimiter(body, p_start, "(", ")")
                ctors.append(_normalize_whitespace(body[p_start + 1 : p_end]))
            attributes[attr_name] = {
                "constructors": sorted(set(ctors)),
                "properties": _extract_public_properties(body),
            }

    diag_path = repo_root / "src/Hexalith.EventStore.RestApi.Generators/RestApiDiagnosticDescriptors.cs"
    diag_clean = strip_csharp_comments(diag_path.read_text(encoding="utf-8"))
    diagnostics: dict[str, dict[str, Any]] = {}
    for m in re.finditer(
        r"public\s+static\s+readonly\s+DiagnosticDescriptor\s+(\w+)\s*=\s*new\s*\(",
        diag_clean,
    ):
        field_name = m.group(1)
        p_start = diag_clean.index("(", m.start())
        p_end = find_matching_delimiter(diag_clean, p_start, "(", ")")
        args = split_top_level(diag_clean[p_start + 1 : p_end], ",")
        if len(args) >= 5:
            diag_id = args[0].strip().strip('"')
            title = args[1].strip().strip('"')
            category = args[3].strip().strip('"')
            severity = args[4].strip()
            diagnostics[diag_id] = {
                "field": field_name,
                "title": title,
                "category": category,
                "severity": severity,
            }

    targets_path = (
        repo_root
        / "src/Hexalith.EventStore.RestApi.Generators/buildTransitive/Hexalith.EventStore.RestApi.Generators.targets"
    )
    targets_root = ET.parse(targets_path).getroot()
    min_sdk: str | None = None
    sdk_diag_codes: set[str] = set()
    for err in targets_root.iter("Error"):
        code = (err.attrib.get("Code") or "").strip()
        if code:
            sdk_diag_codes.add(code)
            diagnostics[code] = {
                "field": "RequireEventStoreRestGeneratorCompilerHost",
                "title": "Unsupported .NET SDK host for RestApi.Generators",
                "category": "MSBuild",
                "severity": "Error",
            }
        cond = err.attrib.get("Condition") or ""
        ver_match = re.search(r"VersionLessThan\([^,]+,\s*'([0-9]+\.[0-9]+\.[0-9]+)'\)", cond)
        if ver_match:
            min_sdk = ver_match.group(1)

    emitter_path = repo_root / "src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs"
    emitter_text = emitter_path.read_text(encoding="utf-8")
    action_bridge_path = repo_root / "src/Hexalith.EventStore.Contracts/Routing/RouteCatalogGeneratedAction.cs"
    action_bridge_text = action_bridge_path.read_text(encoding="utf-8")
    grammar_path = repo_root / "src/Hexalith.EventStore.Contracts/Identity/MessageIdGrammar.cs"
    grammar_text = grammar_path.read_text(encoding="utf-8")

    status_link_contract = {
        "uses_try_select_status_message_id": "TrySelectStatusMessageId(" in emitter_text,
        "no_correlation_id_status_fallback": "MessageId ?? " not in emitter_text
        and "MessageId??" not in emitter_text,
        "bridge_message_id_version_key_present": "MessageIdVersionKey" in action_bridge_text,
        "message_id_grammar_is_valid_present": "bool IsValid(" in grammar_text,
        "manifest_type": "Hexalith.EventStore.RestApi.Generated.RestApiGeneratorManifest",
        "story_2_15_classifications": {
            "generated_202_location": "compatible-behavioral-tightening",
            "Contracts.Identity.MessageIdGrammar": "additive-minor",
            "RouteCatalogGeneratedAction.MessageIdVersionKey": "additive-minor",
            "RouteCatalogGeneratedAction.TrySelectStatusMessageId": "additive-minor",
            "GeneratedRouteCatalogFilter": "internal-behavior-no-api-change",
        },
    }

    return {
        "rest-generator:attributes": dict(sorted(attributes.items())),
        "rest-generator:enums": dict(sorted(enums.items())),
        "rest-generator:diagnostics": {
            "minimum_sdk": min_sdk,
            "diagnostics": dict(sorted(diagnostics.items())),
        },
        "rest-generator:status-link-contract": status_link_contract,
    }


# ---------------------------------------------------------------------------
# Surface Extractor 3: HTTP Endpoints, Headers, Problem Details, OpenAPI
# (Families 2 & 3)
# ---------------------------------------------------------------------------


def _load_admin_inventory_module(repo_root: pathlib.Path) -> Any:
    script_path = repo_root / "scripts/verify-admin-endpoint-inventory.py"
    if not script_path.is_file():
        script_path = ROOT / "scripts/verify-admin-endpoint-inventory.py"
    spec = importlib.util.spec_from_file_location("_verify_admin_endpoint_inventory", script_path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load {script_path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


def _collect_string_constants(repo_root: pathlib.Path, dirs: tuple[str, ...]) -> dict[str, str]:
    """Build ClassName.ConstName -> string value map across specified directories."""

    constants: dict[str, str] = {}
    for rel in dirs:
        base = repo_root / rel
        if not base.is_dir():
            continue
        for cs_path in sorted(base.rglob("*.cs")):
            if "obj" in cs_path.parts or "bin" in cs_path.parts:
                continue
            clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8", errors="ignore"))
            # Find class/struct/record declarations and const strings inside them
            for type_m in re.finditer(
                r"\b(?:public|internal)\s+(?:static\s+|sealed\s+|partial\s+)*(?:class|record|struct)\s+(\w+)\b[^{;]*\{",
                clean,
            ):
                type_name = type_m.group(1)
                b_start = clean.index("{", type_m.start())
                try:
                    b_end = find_matching_delimiter(clean, b_start, "{", "}")
                except ValueError:
                    continue
                body = clean[b_start + 1 : b_end]
                for const_m in re.finditer(
                    r'\b(?:public|internal|private)\s+const\s+string\s+(\w+)\s*=\s*"([^"]*)"\s*;',
                    body,
                ):
                    constants[f"{type_name}.{const_m.group(1)}"] = const_m.group(2)
    return constants


def _resolve_route_expression(expr: str, constants: dict[str, str], local_class: str) -> str:
    raw = expr.strip()
    if not raw:
        return ""
    if raw.startswith('"') and raw.endswith('"'):
        return raw[1:-1]
    # Named parameter like template: "..." or Template = "..."
    if "=" in raw and not raw.startswith('"'):
        raw = raw.split("=", 1)[1].strip()
        if raw.startswith('"') and raw.endswith('"'):
            return raw[1:-1]
    if raw in constants:
        return constants[raw]
    if f"{local_class}.{raw}" in constants:
        return constants[f"{local_class}.{raw}"]
    # Qualified namespace + Type.Const
    parts = raw.split(".")
    if len(parts) >= 2:
        short = f"{parts[-2]}.{parts[-1]}"
        if short in constants:
            return constants[short]
    raise ValueError(f"Unresolved route constant expression: {expr!r} in {local_class}")


def _strip_route_constraints(template: str, admin_mod: Any) -> str:
    return admin_mod.strip_route_constraints(template)


def _join_route(prefix: str, template: str, admin_mod: Any) -> str:
    if template.startswith("/"):
        return "/" + _strip_route_constraints(template.lstrip("/"), admin_mod)
    if not prefix:
        return "/" + _strip_route_constraints(template.lstrip("/"), admin_mod)
    return admin_mod.join_route(prefix, template)


def _extract_gateway_routes(repo_root: pathlib.Path, admin_mod: Any) -> list[dict[str, str]]:
    controllers_dir = repo_root / "src/Hexalith.EventStore/Controllers"
    constants = _collect_string_constants(
        repo_root,
        ("src/Hexalith.EventStore.Contracts", "src/Hexalith.EventStore"),
    )

    # First pass: collect class-level [Route(...)] for every controller class (including partials).
    class_routes: dict[str, str] = {}
    controller_files: list[tuple[pathlib.Path, str, str]] = []
    for cs_path in sorted(controllers_dir.glob("*.cs")):
        clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8"))
        for class_m in re.finditer(
            r"\bpublic\s+(?:sealed\s+|abstract\s+|partial\s+)*class\s+(\w+Controller)\b",
            clean,
        ):
            class_name = class_m.group(1)
            # Look backwards in lines before class_m for [Route(...)]
            prefix_text = clean[: class_m.start()]
            lines = prefix_text.splitlines()
            for line in reversed(lines):
                stripped = line.strip()
                if not stripped:
                    continue
                if stripped.startswith("["):
                    route_m = re.match(r"\[Route\((.+)\)\]$", stripped)
                    if route_m:
                        class_routes[class_name] = _resolve_route_expression(
                            route_m.group(1), constants, class_name
                        )
                    continue
                break
            controller_files.append((cs_path, class_name, clean))

    # Second pass: extract every [HttpGet/Post/Put/Delete/Patch(...)] method in each controller file.
    routes: list[dict[str, str]] = []
    seen_files: set[pathlib.Path] = set()
    for cs_path, class_name, clean in controller_files:
        if cs_path in seen_files:
            continue
        seen_files.add(cs_path)
        prefix = class_routes.get(class_name, "")
        lines = clean.splitlines()
        for idx, line in enumerate(lines):
            # Match any public method header (including nested generics such as Task<ActionResult<T>>);
            # only methods directly preceded by an [Http...] attribute are emitted as routes.
            method_m = re.match(
                r"\s*public\s+(?:(?:async|virtual|override|sealed|new)\s+)*[\w.<>, ?\[\]]+\s+(\w+)\s*\(",
                line,
            )
            if not method_m:
                continue
            action_name = method_m.group(1)
            attrs: list[str] = []
            j = idx - 1
            while j >= 0:
                s = lines[j].strip()
                if s == "":
                    j -= 1
                    continue
                if s.startswith("["):
                    attrs.append(s)
                    j -= 1
                    continue
                break
            for attr in reversed(attrs):
                http_m = re.match(r"\[Http(Get|Post|Put|Delete|Patch)(?:\((.+)\))?\]$", attr)
                if not http_m:
                    continue
                verb = http_m.group(1).upper()
                raw_template = http_m.group(2) or ""
                # Ignore Name = ... secondary arguments
                if raw_template:
                    first_arg = split_top_level(raw_template, ",")[0]
                    template = _resolve_route_expression(first_arg, constants, class_name)
                else:
                    template = ""
                full_path = _join_route(prefix, template, admin_mod)
                routes.append(
                    {
                        "controller": class_name,
                        "action": action_name,
                        "method": verb,
                        "path": full_path,
                    }
                )
    routes.sort(key=lambda r: (r["path"], r["method"], r["controller"], r["action"]))
    return routes


def _extract_admin_routes(repo_root: pathlib.Path, admin_mod: Any) -> list[dict[str, Any]]:
    controllers_dir = repo_root / "src/Hexalith.EventStore.Admin.Server/Controllers"
    routes: list[dict[str, Any]] = []
    for cs_path in sorted(controllers_dir.glob("Admin*Controller.cs")):
        for action in admin_mod.parse_controller(cs_path):
            routes.append(
                {
                    "controller": action.controller,
                    "action": action.name,
                    "method": action.method,
                    "path": action.path,
                    "policy": action.policy,
                    "body_limit": action.body_limit,
                }
            )
    routes.sort(key=lambda r: (r["path"], r["method"], r["controller"], r["action"]))
    return routes


def _extract_domain_service_routes(repo_root: pathlib.Path) -> tuple[list[dict[str, str]], list[str]]:
    path = repo_root / "src/Hexalith.EventStore.DomainService/EventStoreDomainServiceRoutes.cs"
    clean = strip_csharp_comments(path.read_text(encoding="utf-8"))

    probe_m = re.search(r"AnonymousProbeRoutes\s*\{\s*get;\s*\}\s*=\s*\[([^\]]+)\]", clean)
    if probe_m is None:
        raise ValueError(f"Could not extract AnonymousProbeRoutes from {path}")
    probes = sorted(re.findall(r'"([^"]+)"', probe_m.group(1)))

    op_m = re.search(r"Operational\s*\{\s*get;\s*\}\s*=\s*\[", clean)
    if op_m is None:
        raise ValueError(f"Could not extract Operational routes from {path}")
    b_start = clean.index("[", op_m.start())
    b_end = find_matching_delimiter(clean, b_start, "[", "]")
    op_body = clean[b_start + 1 : b_end]
    operational: list[dict[str, str]] = []
    for item_m in re.finditer(r'new\s*\(\s*"([^"]+)"\s*,\s*([^,]+),\s*([^)]+)\)', op_body):
        operational.append(
            {
                "route": item_m.group(1),
                "operation": _normalize_whitespace(item_m.group(2)),
                "policy": _normalize_whitespace(item_m.group(3)),
            }
        )
    operational.sort(key=lambda r: r["route"])
    return operational, probes


def extract_http_endpoints(repo_root: pathlib.Path) -> dict[str, Any]:
    """Extract Gateway, Admin, DomainService endpoints, headers, Problem Details, and OpenAPI."""

    admin_mod = _load_admin_inventory_module(repo_root)
    gateway_routes = _extract_gateway_routes(repo_root, admin_mod)
    admin_routes = _extract_admin_routes(repo_root, admin_mod)
    ds_operational, ds_probes = _extract_domain_service_routes(repo_root)

    # X-Hexalith-* headers across Gateway, Contracts, RestApi.Generators, ServiceDefaults, Client
    custom_headers: set[str] = set()
    for rel in HEADER_SCAN_DIRS:
        base = repo_root / rel
        if not base.is_dir():
            continue
        for cs_path in sorted(base.rglob("*.cs")):
            if "obj" in cs_path.parts or "bin" in cs_path.parts:
                continue
            clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8", errors="ignore"))
            custom_headers.update(re.findall(r"X-Hexalith-[A-Za-z0-9-]+", clean))

    # Problem Details URIs across Gateway, Admin.Server, Contracts
    problem_uris: set[str] = set()
    for rel in PROBLEM_SCAN_DIRS:
        base = repo_root / rel
        if not base.is_dir():
            continue
        for cs_path in sorted(base.rglob("*.cs")):
            if "obj" in cs_path.parts or "bin" in cs_path.parts:
                continue
            clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8", errors="ignore"))
            for uri in re.findall(r"https://hexalith\.io/problems/[a-z0-9-]+(?:/[a-z0-9-]+)?", clean):
                problem_uris.add(uri)

    admin_ext_path = repo_root / "src/Hexalith.EventStore.Admin.Server/Configuration/ServiceCollectionExtensions.cs"
    admin_ext_clean = strip_csharp_comments(admin_ext_path.read_text(encoding="utf-8"))
    spec_ver_m = re.search(r"OpenApiVersion\s*=\s*OpenApiSpecVersion\.(\w+)", admin_ext_clean)
    doc_ver_m = re.search(r'Version\s*=\s*"([^"]+)"', admin_ext_clean)
    title_m = re.search(r'Title\s*=\s*"([^"]+)"', admin_ext_clean)
    admin_openapi = {
        "spec_version": spec_ver_m.group(1) if spec_ver_m else None,
        "document_version": doc_ver_m.group(1) if doc_ver_m else None,
        "title": title_m.group(1) if title_m else None,
    }

    return {
        "http:gateway-routes": gateway_routes,
        "http:admin-routes": admin_routes,
        "http:domain-service-routes": ds_operational,
        "http:domain-service-probes": ds_probes,
        "http:headers": {
            "custom_hexalith_headers": sorted(custom_headers),
            "standard_protocol_headers": sorted(STANDARD_PROTOCOL_HEADERS),
        },
        "http:problem-details": sorted(problem_uris),
        "http:admin-openapi": admin_openapi,
    }


# ---------------------------------------------------------------------------
# Surface Extractor 4: Wire Envelopes, CloudEvents, Pub/Sub Topics, SignalR
# (Families 4 & 5)
# ---------------------------------------------------------------------------


def _extract_record_or_enum_contract(cs_path: pathlib.Path, type_name: str) -> dict[str, Any]:
    clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8"))

    # Enum?
    if re.search(rf"\bpublic\s+enum\s+{re.escape(type_name)}\b", clean):
        return {
            "kind": "enum",
            "name": type_name,
            "members": _extract_enum_members(clean, type_name),
        }

    # Record or class
    decl_m = re.search(
        rf"\bpublic\s+(?:sealed\s+|abstract\s+|partial\s+|readonly\s+)*"
        rf"(?P<kind>record(?:\s+struct|\s+class)?|class|struct)\s+{re.escape(type_name)}\b",
        clean,
    )
    if decl_m is None:
        raise ValueError(f"Could not find public declaration for {type_name} in {cs_path}")
    kind = _normalize_whitespace(decl_m.group("kind"))
    pos = decl_m.end()
    # Skip generic parameters if present
    while pos < len(clean) and clean[pos].isspace():
        pos += 1
    if pos < len(clean) and clean[pos] == "<":
        pos = find_matching_delimiter(clean, pos, "<", ">") + 1
    while pos < len(clean) and clean[pos].isspace():
        pos += 1

    primary_params: list[dict[str, Any]] = []
    if pos < len(clean) and clean[pos] == "(":
        p_end = find_matching_delimiter(clean, pos, "(", ")")
        raw_params = clean[pos + 1 : p_end]
        for raw_param in split_top_level(raw_params, ","):
            cleaned = strip_leading_attributes(raw_param)
            has_default = False
            if "=" in cleaned:
                # Split at top-level '='
                eq_parts = split_top_level(cleaned, "=")
                if len(eq_parts) >= 2:
                    has_default = True
                    cleaned = eq_parts[0].strip()
            # Parameter syntax: [modifiers] Type Name
            tokens = cleaned.rsplit(None, 1)
            if len(tokens) == 2:
                param_type, param_name = _normalize_whitespace(tokens[0]), tokens[1].strip()
                primary_params.append(
                    {
                        "name": param_name,
                        "type": param_type,
                        "has_default": has_default,
                    }
                )
        pos = p_end + 1

    # Extract body public properties (if body exists before ';')
    properties: list[dict[str, Any]] = []
    next_brace = clean.find("{", pos)
    next_semi = clean.find(";", pos)
    if next_brace != -1 and (next_semi == -1 or next_brace < next_semi):
        b_end = find_matching_delimiter(clean, next_brace, "{", "}")
        body = clean[next_brace + 1 : b_end]
        properties = _extract_public_properties(body)

    # Also include primary-constructor parameters as public properties if record
    prop_names = {p["name"] for p in properties}
    if kind.startswith("record"):
        for param in primary_params:
            if param["name"] not in prop_names:
                properties.append({"name": param["name"], "type": param["type"]})
                prop_names.add(param["name"])
    properties.sort(key=lambda p: p["name"])

    return {
        "kind": kind,
        "name": type_name,
        "primary_constructor_parameters": primary_params,
        "public_properties": properties,
    }


def _extract_cloudevents_contract(repo_root: pathlib.Path) -> dict[str, Any]:
    pub_path = repo_root / "src/Hexalith.EventStore.Server/Events/EventPublisher.cs"
    raw = pub_path.read_text(encoding="utf-8")
    clean = strip_csharp_comments(raw)

    spec_m = re.search(r"CloudEvents\s+([0-9]+\.[0-9]+)", raw)
    type_m = re.search(r'\["cloudevent\.type"\]\s*=\s*([^,\n]+)', clean)
    source_m = re.search(r'\["cloudevent\.source"\]\s*=\s*([^,\n]+)', clean)
    id_m = re.search(r'\["cloudevent\.id"\]\s*=\s*([^,\n]+)', clean)
    if not (spec_m and type_m and source_m and id_m):
        raise ValueError(f"Could not extract CloudEvents bindings from {pub_path}")
    return {
        "spec_version": spec_m.group(1),
        "type_binding": _normalize_whitespace(type_m.group(1)),
        "source_template": _normalize_whitespace(source_m.group(1)),
        "id_binding": _normalize_whitespace(id_m.group(1)),
    }


def _extract_pubsub_topics_contract(repo_root: pathlib.Path) -> dict[str, Any]:
    id_path = repo_root / "src/Hexalith.EventStore.Contracts/Identity/AggregateIdentity.cs"
    id_clean = strip_csharp_comments(id_path.read_text(encoding="utf-8"))
    topic_m = re.search(r"public\s+string\s+PubSubTopic\s*=>\s*([^;]+);", id_clean)
    if topic_m is None:
        raise ValueError(f"Could not extract AggregateIdentity.PubSubTopic from {id_path}")

    opts_path = repo_root / "src/Hexalith.EventStore.Server/Configuration/EventPublisherOptions.cs"
    opts_clean = strip_csharp_comments(opts_path.read_text(encoding="utf-8"))
    pubsub_name_m = re.search(r'public\s+string\s+PubSubName\s*\{[^}]*\}\s*=\s*"([^"]+)"\s*;', opts_clean)
    dl_prefix_m = re.search(r'public\s+string\s+DeadLetterTopicPrefix\s*\{[^}]*\}\s*=\s*"([^"]+)"\s*;', opts_clean)
    dl_method_m = re.search(
        r"public\s+string\s+GetDeadLetterTopic\([^)]*\)\s*\{\s*ArgumentNullException\.ThrowIfNull\([^)]*\);\s*return\s+([^;]+);",
        opts_clean,
    )
    if not (pubsub_name_m and dl_prefix_m and dl_method_m):
        raise ValueError(f"Could not extract EventPublisherOptions topic defaults from {opts_path}")

    return {
        "aggregate_identity_pubsub_topic_expression": _normalize_whitespace(topic_m.group(1)),
        "default_pubsub_name": pubsub_name_m.group(1),
        "default_dead_letter_topic_prefix": dl_prefix_m.group(1),
        "dead_letter_topic_expression": _normalize_whitespace(dl_method_m.group(1)),
    }


def _extract_signalr_contract(repo_root: pathlib.Path) -> dict[str, Any]:
    hub_path = repo_root / "src/Hexalith.EventStore/SignalRHub/ProjectionChangedHub.cs"
    hub_clean = strip_csharp_comments(hub_path.read_text(encoding="utf-8"))
    hub_path_m = re.search(r'public\s+const\s+string\s+HubPath\s*=\s*"([^"]+)"\s*;', hub_clean)
    if hub_path_m is None:
        raise ValueError(f"Could not extract HubPath from {hub_path}")

    # Hub methods (public non-override methods on ProjectionChangedHub)
    hub_methods: list[dict[str, str]] = []
    for m in re.finditer(
        r"\bpublic\s+(?:async\s+)?(Task(?:<[^>]+>)?|int|long|string|bool|void)\s+(\w+)\s*\(",
        hub_clean,
    ):
        # Skip overrides (OnConnectedAsync / OnDisconnectedAsync)
        line_start = hub_clean.rfind("\n", 0, m.start()) + 1
        if "override " in hub_clean[line_start : m.start()]:
            continue
        p_start = hub_clean.index("(", m.start())
        p_end = find_matching_delimiter(hub_clean, p_start, "(", ")")
        hub_methods.append(
            {
                "name": m.group(2),
                "return_type": _normalize_whitespace(m.group(1)),
                "parameters": _normalize_whitespace(hub_clean[p_start + 1 : p_end]),
            }
        )
    hub_methods.sort(key=lambda item: (item["name"], item["parameters"]))

    client_path = repo_root / "src/Hexalith.EventStore/SignalRHub/IProjectionChangedClient.cs"
    client_clean = strip_csharp_comments(client_path.read_text(encoding="utf-8"))
    client_methods = _extract_interface_methods(client_clean, "IProjectionChangedClient")

    limits_path = repo_root / "src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedMetadataLimits.cs"
    limits_clean = strip_csharp_comments(limits_path.read_text(encoding="utf-8"))
    max_entries_m = re.search(r"public\s+const\s+int\s+MaximumEntries\s*=\s*([0-9_]+)\s*;", limits_clean)
    max_bytes_m = re.search(r"public\s+const\s+int\s+MaximumSerializedUtf8Bytes\s*=\s*([0-9_]+)\s*;", limits_clean)
    min_bytes_m = re.search(r"public\s+const\s+int\s+MinimumSerializedUtf8Bytes\s*=\s*([0-9_]+)\s*;", limits_clean)
    if not (max_entries_m and max_bytes_m and min_bytes_m):
        raise ValueError(f"Could not extract SignalR metadata ceilings from {limits_path}")

    return {
        "hub_path": hub_path_m.group(1),
        "hub_methods": hub_methods,
        "client_methods": client_methods,
        "metadata_ceilings": {
            "maximum_entries": int(max_entries_m.group(1).replace("_", "")),
            "maximum_serialized_utf8_bytes": int(max_bytes_m.group(1).replace("_", "")),
            "minimum_serialized_utf8_bytes": int(min_bytes_m.group(1).replace("_", "")),
        },
    }


def extract_wire_envelopes(repo_root: pathlib.Path) -> dict[str, Any]:
    """Extract wire envelopes, FR37 stream contracts, CloudEvents, Pub/Sub topics, and SignalR."""

    surfaces: dict[str, Any] = {}
    for surface_id, rel_path, type_name in WIRE_TYPE_SPECS:
        surfaces[surface_id] = _extract_record_or_enum_contract(repo_root / rel_path, type_name)
    surfaces["wire:cloudevents"] = _extract_cloudevents_contract(repo_root)
    surfaces["wire:pubsub-topics"] = _extract_pubsub_topics_contract(repo_root)
    surfaces["wire:signalr"] = _extract_signalr_contract(repo_root)
    return dict(sorted(surfaces.items()))


# ---------------------------------------------------------------------------
# Surface Extractor 5: DAPR Actor Interfaces (Family 5)
# ---------------------------------------------------------------------------


def _extract_interface_methods(clean_text: str, interface_name: str) -> list[dict[str, str]]:
    """Extract all method signatures from an interface using balanced delimiters.

    Handles arbitrarily nested generics such as
    ``Task<DeletionConsumptionOriginal<DeletionBatchConsumptionRequest>?>``.
    """

    match = re.search(
        rf"\bpublic\s+(?:partial\s+)?interface\s+{re.escape(interface_name)}\b[^{{;]*\{{",
        clean_text,
    )
    if match is None:
        return []
    brace_start = clean_text.index("{", match.start())
    brace_end = find_matching_delimiter(clean_text, brace_start, "{", "}")
    body = clean_text[brace_start + 1 : brace_end]

    methods: list[dict[str, str]] = []
    # Walk statements inside the interface body at brace depth 0
    pos = 0
    n = len(body)
    while pos < n:
        # Skip whitespace
        while pos < n and body[pos].isspace():
            pos += 1
        if pos >= n:
            break
        # Skip leading attributes [...]
        while pos < n and body[pos] == "[":
            end_attr = find_matching_delimiter(body, pos, "[", "]")
            pos = end_attr + 1
            while pos < n and body[pos].isspace():
                pos += 1
        if pos >= n:
            break
        # Scan until ';', '{', or '(' at depth 0
        stmt_start = pos
        angle = 0
        paren_idx = -1
        semi_idx = -1
        brace_idx = -1
        i = pos
        while i < n:
            ch = body[i]
            if ch == "<":
                angle += 1
            elif ch == ">":
                angle = max(0, angle - 1)
            elif ch == "(" and angle == 0:
                paren_idx = i
                break
            elif ch == "{" and angle == 0:
                brace_idx = i
                break
            elif ch == ";" and angle == 0:
                semi_idx = i
                break
            i += 1

        if paren_idx != -1:
            header = _normalize_whitespace(body[stmt_start:paren_idx])
            p_end = find_matching_delimiter(body, paren_idx, "(", ")")
            params = _normalize_whitespace(body[paren_idx + 1 : p_end])
            # Advance past trailing constraints/default body or ';'
            tail_pos = p_end + 1
            while tail_pos < n and body[tail_pos] not in ";{":
                tail_pos += 1
            if tail_pos < n and body[tail_pos] == "{":
                tail_pos = find_matching_delimiter(body, tail_pos, "{", "}") + 1
            else:
                tail_pos = tail_pos + 1 if tail_pos < n else n
            pos = tail_pos

            # Parse return type + method name (may include generic method <T>)
            header_no_generic = header
            method_generic = ""
            if header.endswith(">"):
                # Find matching '<' from right
                depth = 0
                for k in range(len(header) - 1, -1, -1):
                    if header[k] == ">":
                        depth += 1
                    elif header[k] == "<":
                        depth -= 1
                        if depth == 0:
                            method_generic = header[k:]
                            header_no_generic = header[:k].strip()
                            break
            parts = header_no_generic.rsplit(None, 1)
            if len(parts) == 2:
                return_type, method_name = parts[0], parts[1] + method_generic
                methods.append(
                    {
                        "name": method_name,
                        "return_type": _normalize_whitespace(return_type),
                        "parameters": params,
                    }
                )
        elif brace_idx != -1:
            # Property or nested block: skip
            pos = find_matching_delimiter(body, brace_idx, "{", "}") + 1
        elif semi_idx != -1:
            pos = semi_idx + 1
        else:
            break

    methods.sort(key=lambda item: (item["name"], item["parameters"], item["return_type"]))
    return methods


def extract_dapr_actors(repo_root: pathlib.Path) -> dict[str, dict[str, Any]]:
    """Extract public ``IActor`` interfaces from the 14 manifest packages ONLY."""

    manifest = load_release_manifest(repo_root / "tools/release-packages.json", repo_root)
    actors: dict[str, dict[str, Any]] = {}
    for pkg in manifest:
        for cs_path in resolve_project_csharp_files(pkg.project_path, repo_root):
            clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8", errors="ignore"))
            for m in re.finditer(r"\bpublic\s+(?:partial\s+)?interface\s+(I\w+)\s*:\s*([^{;]+)\{", clean):
                iface_name = m.group(1)
                bases = [b.strip() for b in m.group(2).split(",")]
                if not any(b == "IActor" or b.endswith(".IActor") for b in bases):
                    continue
                methods = _extract_interface_methods(clean, iface_name)
                surface_id = f"dapr:actor:{iface_name}"
                actors[surface_id] = {
                    "interface": iface_name,
                    "package_id": pkg.package_id,
                    "file": cs_path.resolve().relative_to(repo_root.resolve()).as_posix(),
                    "methods": methods,
                }
    return dict(sorted(actors.items()))


# ---------------------------------------------------------------------------
# Surface Extractor 6: [Obsolete] Scanner (Family 1, linked files + enums/interfaces)
# ---------------------------------------------------------------------------


def _find_enclosing_public_type(clean: str, pos: int) -> tuple[str | None, str | None]:
    """Return ``(type_kind, type_name)`` if ``pos`` is directly inside a public type."""

    # Walk backwards to find enclosing '{' depths
    best: tuple[str, str] | None = None
    for m in re.finditer(
        r"\bpublic\s+(?:sealed\s+|abstract\s+|static\s+|partial\s+|readonly\s+)*"
        r"(enum|interface|class|record(?:\s+struct|\s+class)?|struct)\s+(\w+)\b[^{;]*\{",
        clean[:pos],
    ):
        b_start = clean.index("{", m.start())
        try:
            b_end = find_matching_delimiter(clean, b_start, "{", "}")
        except ValueError:
            continue
        if b_start < pos < b_end:
            best = (_normalize_whitespace(m.group(1)), m.group(2))
    return best if best is not None else (None, None)


def _iter_obsolete_attributes(clean: str) -> list[tuple[int, int, str, bool]]:
    """Find all [Obsolete...] attributes using balanced bracket/paren parsing.

    Handles parentheses inside messages (e.g. ``[Obsolete("Use Foo()")]``) and
    comma-separated multi-attribute lists (e.g. ``[Obsolete("..."), EditorBrowsable(...)]``).
    Returns ``(bracket_start, bracket_end_exclusive, message, is_error)``.
    """

    results: list[tuple[int, int, str, bool]] = []
    pos = 0
    n = len(clean)
    while pos < n:
        ch = clean[pos]
        if ch == '"':
            pos += 1
            while pos < n:
                if clean[pos] == "\\" and pos + 1 < n:
                    pos += 2
                    continue
                if clean[pos] == '"':
                    pos += 1
                    break
                pos += 1
            continue
        if ch == "'":
            pos += 1
            while pos < n:
                if clean[pos] == "\\" and pos + 1 < n:
                    pos += 2
                    continue
                if clean[pos] == "'":
                    pos += 1
                    break
                pos += 1
            continue
        if ch == "[":
            try:
                end = find_matching_delimiter(clean, pos, "[", "]")
            except ValueError:
                pos += 1
                continue
            inner = clean[pos + 1 : end].strip()
            # Optional attribute target specifier (e.g. `method:`, `property:`)
            if ":" in inner and not inner.startswith('"'):
                target_prefix, rest = inner.split(":", 1)
                if re.fullmatch(r"[A-Za-z_]\w*", target_prefix.strip()):
                    inner = rest.strip()
            for item in split_top_level(inner, ","):
                attr = item.strip()
                head_m = re.match(r"^(?:System\.)?Obsolete(?:Attribute)?(?:\s*(\())?", attr)
                if not head_m:
                    continue
                if head_m.group(1) == "(":
                    p_start = attr.index("(")
                    try:
                        p_end = find_matching_delimiter(attr, p_start, "(", ")")
                    except ValueError:
                        continue
                    if attr[p_end + 1 :].strip():
                        continue
                    raw_args = attr[p_start + 1 : p_end].strip()
                elif attr != head_m.group(0):
                    continue
                else:
                    raw_args = ""
                message = ""
                is_error = False
                if raw_args:
                    args = split_top_level(raw_args, ",")
                    if args:
                        arg0 = args[0].strip()
                        if arg0.startswith('"') and arg0.endswith('"') and len(arg0) >= 2:
                            message = arg0[1:-1]
                        else:
                            message = arg0
                    if len(args) >= 2 and "true" in args[1].casefold():
                        is_error = True
                results.append((pos, end + 1, message, is_error))
            pos = end + 1
            continue
        pos += 1
    return results


def extract_obsolete_symbols(repo_root: pathlib.Path) -> list[dict[str, Any]]:
    """Scan all 14 manifest packages (including linked <Compile Include> files) for [Obsolete].

    Detects public types, constructors, events, properties, methods, fields,
    and enum/interface members (which omit ``public``).
    """

    manifest = load_release_manifest(repo_root / "tools/release-packages.json", repo_root)
    ns_re = re.compile(r"\bnamespace\s+([A-Za-z_][\w.]*)\s*[;{]")
    found: dict[str, dict[str, Any]] = {}

    for pkg in manifest:
        for cs_path in resolve_project_csharp_files(pkg.project_path, repo_root):
            clean = strip_csharp_comments(cs_path.read_text(encoding="utf-8", errors="ignore"))
            if "Obsolete" not in clean:
                continue
            ns_match = ns_re.search(clean)
            namespace = ns_match.group(1) if ns_match else ""
            rel_file = cs_path.resolve().relative_to(repo_root.resolve()).as_posix()

            for obs_start, obs_end, message, is_error in _iter_obsolete_attributes(clean):
                # Advance past any sibling attributes after this attribute bracket
                after = clean[obs_end:]
                after_stripped = strip_leading_attributes(after)
                enclosing_kind, enclosing_name = _find_enclosing_public_type(clean, obs_start)

                symbol_name: str | None = None
                # 1. Public type declaration
                type_m = re.match(
                    r"public\s+(?:sealed\s+|abstract\s+|static\s+|partial\s+|readonly\s+)*"
                    r"(?:class|record(?:\s+struct|\s+class)?|struct|interface|enum|delegate\s+\S+)\s+(\w+)\b",
                    after_stripped,
                )
                if type_m:
                    if enclosing_name:
                        symbol_name = f"{namespace}.{enclosing_name}.{type_m.group(1)}"
                    else:
                        symbol_name = f"{namespace}.{type_m.group(1)}"
                # 2. Enum member inside a public enum (no 'public' keyword!)
                elif enclosing_kind == "enum" and enclosing_name:
                    enum_member_m = re.match(r"(\w+)\s*(?:=|,|\}|$)", after_stripped)
                    if enum_member_m:
                        symbol_name = f"{namespace}.{enclosing_name}.{enum_member_m.group(1)}"
                # 3. Interface member (including event) inside a public interface
                elif enclosing_kind == "interface" and enclosing_name:
                    iface_event_m = re.match(
                        r"(?:public\s+|new\s+|static\s+)*event\s+[A-Za-z_][\w.<>, ?\[\]]+\s+(\w+)\s*(?:\{|;)",
                        after_stripped,
                    )
                    iface_member_m = re.match(
                        r"(?:public\s+|new\s+|static\s+)*[A-Za-z_][\w.<>, ?\[\]]+\s+(\w+)\s*(?:\(|<|\{|=>)",
                        after_stripped,
                    )
                    if iface_event_m:
                        symbol_name = f"{namespace}.{enclosing_name}.{iface_event_m.group(1)}"
                    elif iface_member_m:
                        symbol_name = f"{namespace}.{enclosing_name}.{iface_member_m.group(1)}"
                # 4. Public constructor, event, or member inside a public class/record/struct
                elif enclosing_name:
                    ctor_m = re.match(rf"public\s+{re.escape(enclosing_name)}\s*\(", after_stripped)
                    event_m = re.match(
                        r"public\s+(?:(?:static|virtual|override|new|sealed|abstract)\s+)*"
                        r"event\s+[A-Za-z_][\w.<>, ?\[\]]+\s+(\w+)\s*(?:\{|;)",
                        after_stripped,
                    )
                    pub_member_m = re.match(
                        r"public\s+(?:(?:static|virtual|override|new|sealed|readonly|async|const|required)\s+)*"
                        r"[A-Za-z_][\w.<>, ?\[\]]+\s+(\w+)\s*(?:\(|<|\{|=>|=|;)",
                        after_stripped,
                    )
                    if ctor_m:
                        symbol_name = f"{namespace}.{enclosing_name}..ctor"
                    elif event_m:
                        symbol_name = f"{namespace}.{enclosing_name}.{event_m.group(1)}"
                    elif pub_member_m:
                        symbol_name = f"{namespace}.{enclosing_name}.{pub_member_m.group(1)}"

                if symbol_name:
                    key = f"{pkg.package_id}::{symbol_name}"
                    found[key] = {
                        "symbol": symbol_name,
                        "package_id": pkg.package_id,
                        "file": rel_file,
                        "message": message,
                        "is_error": is_error,
                    }

    return sorted(found.values(), key=lambda item: (item["symbol"], item["package_id"]))


# ---------------------------------------------------------------------------
# Full Baseline Extraction & Generation from git archive v8.0.0
# ---------------------------------------------------------------------------


def extract_all_non_assembly_surfaces(
    repo_root: pathlib.Path,
    package_directory: pathlib.Path | None = None,
    *,
    expected_version: str | None = None,
) -> dict[str, dict[str, Any]]:
    """Extract all 5 non-assembly baseline snapshots plus obsolete symbols."""

    return {
        "nuget-packages.json": {
            "schema_version": 1,
            "baseline_tag": BASELINE_TAG,
            "baseline_commit": BASELINE_COMMIT,
            "surfaces": extract_nuget_packages(repo_root, package_directory, expected_version=expected_version),
        },
        "rest-generator.json": {
            "schema_version": 1,
            "baseline_tag": BASELINE_TAG,
            "baseline_commit": BASELINE_COMMIT,
            "surfaces": extract_rest_generator(repo_root),
        },
        "http-endpoints.json": {
            "schema_version": 1,
            "baseline_tag": BASELINE_TAG,
            "baseline_commit": BASELINE_COMMIT,
            "surfaces": extract_http_endpoints(repo_root),
        },
        "wire-envelopes.json": {
            "schema_version": 1,
            "baseline_tag": BASELINE_TAG,
            "baseline_commit": BASELINE_COMMIT,
            "surfaces": extract_wire_envelopes(repo_root),
        },
        "dapr-actors.json": {
            "schema_version": 1,
            "baseline_tag": BASELINE_TAG,
            "baseline_commit": BASELINE_COMMIT,
            "surfaces": extract_dapr_actors(repo_root),
        },
        "obsolete-symbols.json": {
            "schema_version": 1,
            "baseline_tag": BASELINE_TAG,
            "baseline_commit": BASELINE_COMMIT,
            "surfaces": {"obsolete-symbols": extract_obsolete_symbols(repo_root)},
        },
    }


def load_baselines(baselines_dir: pathlib.Path) -> dict[str, dict[str, Any]]:
    """Load the committed non-assembly JSON baseline snapshots."""

    filenames = (
        "nuget-packages.json",
        "rest-generator.json",
        "http-endpoints.json",
        "wire-envelopes.json",
        "dapr-actors.json",
        "obsolete-symbols.json",
    )
    loaded: dict[str, dict[str, Any]] = {}
    for filename in filenames:
        data = _load_json(baselines_dir / filename)
        if data.get("baseline_commit") != BASELINE_COMMIT or data.get("baseline_tag") != BASELINE_TAG:
            raise ValueError(
                f"Baseline {filename} must be anchored to {BASELINE_TAG} ({BASELINE_COMMIT})."
            )
        if not isinstance(data.get("surfaces"), dict) or not data["surfaces"]:
            raise ValueError(f"Baseline {filename} must define a non-empty 'surfaces' object.")
        loaded[filename] = data
    return loaded


def generate_baselines_from_git_tag(
    repo_root: pathlib.Path,
    output_dir: pathlib.Path,
    *,
    classification_path: pathlib.Path | None = None,
) -> dict[str, dict[str, Any]]:
    """Extract ``git archive <tag>`` into a temp directory and write deterministic JSON baselines."""

    actual_commit = subprocess.check_output(
        ["git", "rev-parse", f"{BASELINE_TAG}^{{commit}}"], cwd=repo_root, text=True
    ).strip()
    if actual_commit != BASELINE_COMMIT:
        raise ValueError(
            f"Git tag {BASELINE_TAG} resolved to {actual_commit}, expected pinned baseline {BASELINE_COMMIT}."
        )

    with tempfile.TemporaryDirectory(prefix="eventstore-baseline-") as temp_dir:
        extract_dir = pathlib.Path(temp_dir) / "src"
        extract_dir.mkdir()
        tar_bytes = subprocess.check_output(["git", "archive", "--format=tar", actual_commit], cwd=repo_root)
        tar_path = pathlib.Path(temp_dir) / "archive.tar"
        tar_path.write_bytes(tar_bytes)
        with tarfile.open(tar_path, "r") as tar:
            tar.extractall(extract_dir, filter="data")

        snapshots = extract_all_non_assembly_surfaces(extract_dir)
        if classification_path is not None:
            classification = _load_json(classification_path)
            tagged = _load_json(extract_dir / AC4_CLASSIFICATION_RELATIVE_PATH)
            for sid, snapshot in extract_ac4_live_state(extract_dir).items():
                entry = classification["surfaces"][sid]
                entry["baseline_snapshot"] = snapshot
                entry["baseline_approval_id"] = tagged["surfaces"][sid].get("approved_proposal_id")
            classification.update(baseline_tag=BASELINE_TAG, baseline_version=BASELINE_VERSION, baseline_commit=BASELINE_COMMIT)
            classification_path.write_text(json.dumps(classification, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
        output_dir.mkdir(parents=True, exist_ok=True)
        for filename in (
            "nuget-packages.json",
            "rest-generator.json",
            "http-endpoints.json",
            "wire-envelopes.json",
            "dapr-actors.json",
            "obsolete-symbols.json",
        ):
            _write_json(output_dir / filename, snapshots[filename])
        return snapshots


# ---------------------------------------------------------------------------
# Inventory Validation & Canonical Surface-ID Cross-Checks (F1)
# ---------------------------------------------------------------------------


def collect_extracted_surface_ids(
    manifest: list[ManifestPackage],
    snapshots: dict[str, dict[str, Any]],
    ac4_ids: set[str],
) -> set[str]:
    """Collect the complete canonical set of surface IDs from manifest + baselines + AC4."""

    surface_ids: set[str] = {f"api:{pkg.package_id}" for pkg in manifest}
    surface_ids.add("obsolete-symbols")
    surface_ids.update(ac4_ids)
    for filename in (
        "nuget-packages.json",
        "rest-generator.json",
        "http-endpoints.json",
        "wire-envelopes.json",
        "dapr-actors.json",
    ):
        surface_ids.update(snapshots[filename]["surfaces"].keys())
    return surface_ids


def validate_inventory(
    repo_root: pathlib.Path,
    inventory: dict[str, Any],
    baselines: dict[str, dict[str, Any]],
    candidate_snapshots: dict[str, dict[str, Any]],
    ac4_classification: dict[str, Any],
    registry: dict[str, Any],
) -> list[str]:
    """Fail-closed validation of inventory completeness and cross-artifact surface_id alignment."""

    errors: list[str] = []
    manifest = load_release_manifest(repo_root / "tools/release-packages.json", repo_root)
    manifest_ids = {pkg.package_id for pkg in manifest}

    if len(manifest_ids) != EXPECTED_PACKAGE_COUNT:
        errors.append(f"Expected {EXPECTED_PACKAGE_COUNT} manifest packages, found {len(manifest_ids)}.")

    if (inventory.get("baseline_tag") != BASELINE_TAG or inventory.get("baseline_commit") != BASELINE_COMMIT
            or inventory.get("baseline_version") != BASELINE_VERSION):
        errors.append(
            f"Inventory baseline anchor must be {BASELINE_TAG} ({BASELINE_COMMIT})."
        )

    inv_packages = inventory.get("packages")
    if not isinstance(inv_packages, list):
        errors.append("Inventory 'packages' must be a list.")
        inv_pkg_ids: set[str] = set()
    else:
        inv_pkg_ids = {p.get("id") for p in inv_packages if isinstance(p, dict) and isinstance(p.get("id"), str)}
    missing_pkgs = sorted(manifest_ids - inv_pkg_ids)
    extra_pkgs = sorted(inv_pkg_ids - manifest_ids)
    if missing_pkgs:
        errors.append("Inventory omits manifest packages: " + ", ".join(missing_pkgs))
    if extra_pkgs:
        errors.append("Inventory declares unexpected non-manifest packages: " + ", ".join(extra_pkgs))

    # All 6 NFR12 surface families must be present
    families = inventory.get("surface_families")
    if not isinstance(families, dict):
        errors.append("Inventory 'surface_families' must be an object.")
    else:
        missing_families = [f for f in REQUIRED_SURFACE_FAMILIES if f not in families]
        if missing_families:
            errors.append("Inventory omits required NFR12 surface families: " + ", ".join(missing_families))

    # Canonical surface_ids list
    raw_surface_ids = inventory.get("surface_ids")
    if not isinstance(raw_surface_ids, list) or not all(isinstance(s, str) and s for s in raw_surface_ids):
        errors.append("Inventory 'surface_ids' must be a non-empty list of strings.")
        return errors
    if len(raw_surface_ids) != len(set(raw_surface_ids)):
        errors.append("Inventory 'surface_ids' contains duplicate entries.")
    declared_ids = set(raw_surface_ids)

    ac4_surfaces = ac4_classification.get("surfaces", {})
    ac4_ids = set(ac4_surfaces.keys()) if isinstance(ac4_surfaces, dict) else set()

    baseline_ids = collect_extracted_surface_ids(manifest, baselines, ac4_ids)
    candidate_ids = collect_extracted_surface_ids(manifest, candidate_snapshots, ac4_ids)

    # Enforce:
    # 1. baseline_ids <= declared_ids (no baseline surface omitted from inventory)
    # 2. candidate_ids <= declared_ids (no uninventoried candidate surface)
    # 3. declared_ids <= (baseline_ids | candidate_ids) (no phantom surface absent from both)
    missing_in_inventory_from_baseline = sorted(baseline_ids - declared_ids)
    if missing_in_inventory_from_baseline:
        errors.append(
            "Baseline surfaces missing from inventory surface_ids: "
            + ", ".join(missing_in_inventory_from_baseline)
        )
    phantom_declared = sorted(declared_ids - (baseline_ids | candidate_ids))
    if phantom_declared:
        errors.append(
            "Inventory declares phantom surface_ids absent from both baseline and candidate: "
            + ", ".join(phantom_declared)
        )

    # Uninventoried new surfaces in candidate fail closed!
    uninventoried_candidate = sorted(candidate_ids - declared_ids)
    if uninventoried_candidate:
        errors.append(
            "Candidate introduces uninventoried public surfaces: "
            + ", ".join(uninventoried_candidate)
        )

    # Validate registry proposal surface IDs against inventory surface_ids
    for proposal in registry.get("proposals", []):
        if not isinstance(proposal, dict):
            continue
        pid = proposal.get("proposal_id", "<unknown>")
        affected = proposal.get("affected_surface_ids", [])
        if isinstance(affected, list):
            unknown = sorted(s for s in affected if s not in declared_ids)
            if unknown:
                errors.append(
                    f"Proposal {pid} references unknown surface_ids not in inventory: "
                    + ", ".join(unknown)
                )

    return errors


# ---------------------------------------------------------------------------
# Baseline Comparison Engine (Additive vs Breaking)
# ---------------------------------------------------------------------------


def _compare_nuget_surface(
    surface_id: str,
    base: dict[str, Any],
    cand: dict[str, Any],
    *,
    ignore_additive_dependencies: bool = False,
) -> list[CompatibilityChange]:
    changes: list[CompatibilityChange] = []
    base_tfms = set(base.get("target_frameworks", []))
    cand_tfms = set(cand.get("target_frameworks", []))
    if base_tfms - cand_tfms:
        changes.append(
            CompatibilityChange(
                surface_id,
                "breaking",
                f"Removed target frameworks: {sorted(base_tfms - cand_tfms)}",
            )
        )
    if cand_tfms - base_tfms:
        changes.append(
            CompatibilityChange(
                surface_id,
                "additive",
                f"Added target frameworks: {sorted(cand_tfms - base_tfms)}",
            )
        )

    base_types = set(base.get("package_types", []))
    cand_types = set(cand.get("package_types", []))
    if base_types != cand_types:
        changes.append(
            CompatibilityChange(
                surface_id,
                "breaking",
                f"Package types changed from {sorted(base_types)} to {sorted(cand_types)}",
            )
        )

    base_assets = set(base.get("asset_prefixes", []))
    cand_assets = set(cand.get("asset_prefixes", []))
    if base_assets - cand_assets:
        changes.append(
            CompatibilityChange(
                surface_id,
                "breaking",
                f"Removed NuGet asset prefixes: {sorted(base_assets - cand_assets)}",
            )
        )
    if cand_assets - base_assets:
        changes.append(
            CompatibilityChange(
                surface_id,
                "additive",
                f"Added NuGet asset prefixes: {sorted(cand_assets - base_assets)}",
            )
        )

    base_deps = set(base.get("dependencies", []))
    cand_deps = set(cand.get("dependencies", []))
    if base_deps - cand_deps:
        changes.append(
            CompatibilityChange(
                surface_id,
                "breaking",
                f"Removed NuGet dependencies: {sorted(base_deps - cand_deps)}",
            )
        )
    if not ignore_additive_dependencies and (cand_deps - base_deps):
        changes.append(
            CompatibilityChange(
                surface_id,
                "additive",
                f"Added NuGet dependencies: {sorted(cand_deps - base_deps)}",
            )
        )
    return changes


def _compare_record_or_enum_surface(
    surface_id: str, base: dict[str, Any], cand: dict[str, Any]
) -> list[CompatibilityChange]:
    changes: list[CompatibilityChange] = []
    if base.get("kind") != cand.get("kind"):
        changes.append(
            CompatibilityChange(
                surface_id,
                "breaking",
                f"Type kind changed from {base.get('kind')} to {cand.get('kind')}",
            )
        )
        return changes

    if base.get("kind") == "enum":
        base_members = {m["name"]: m["value"] for m in base.get("members", [])}
        cand_members = {m["name"]: m["value"] for m in cand.get("members", [])}
        for name, val in base_members.items():
            if name not in cand_members:
                changes.append(
                    CompatibilityChange(surface_id, "breaking", f"Removed enum member {name}={val}")
                )
            elif cand_members[name] != val:
                changes.append(
                    CompatibilityChange(
                        surface_id,
                        "breaking",
                        f"Changed enum ordinal for {name}: {val} -> {cand_members[name]}",
                    )
                )
        for name, val in cand_members.items():
            if name not in base_members:
                changes.append(
                    CompatibilityChange(surface_id, "additive", f"Added enum member {name}={val}")
                )
        return changes

    # Record / class primary constructor parameters (F7: non-optional appended param is BREAKING!)
    base_params = base.get("primary_constructor_parameters", [])
    cand_params = cand.get("primary_constructor_parameters", [])
    if len(cand_params) < len(base_params):
        changes.append(
            CompatibilityChange(
                surface_id,
                "breaking",
                f"Removed primary constructor parameters: {len(base_params)} -> {len(cand_params)}",
            )
        )
    else:
        for idx, b_param in enumerate(base_params):
            c_param = cand_params[idx]
            if b_param["name"] != c_param["name"] or b_param["type"] != c_param["type"]:
                changes.append(
                    CompatibilityChange(
                        surface_id,
                        "breaking",
                        f"Changed primary constructor parameter #{idx}: "
                        f"{b_param['type']} {b_param['name']} -> {c_param['type']} {c_param['name']}",
                    )
                )
            elif b_param.get("has_default") and not c_param.get("has_default"):
                changes.append(
                    CompatibilityChange(
                        surface_id,
                        "breaking",
                        f"Removed default value on primary constructor parameter {b_param['name']}",
                    )
                )
        for idx in range(len(base_params), len(cand_params)):
            c_param = cand_params[idx]
            if c_param.get("has_default"):
                changes.append(
                    CompatibilityChange(
                        surface_id,
                        "additive",
                        f"Appended optional primary constructor parameter {c_param['type']} {c_param['name']}",
                    )
                )
            else:
                changes.append(
                    CompatibilityChange(
                        surface_id,
                        "breaking",
                        f"Appended non-optional primary constructor parameter {c_param['type']} {c_param['name']}",
                    )
                )

    # Public properties
    base_props = {p["name"]: p["type"] for p in base.get("public_properties", [])}
    cand_props = {p["name"]: p["type"] for p in cand.get("public_properties", [])}
    for name, ptype in base_props.items():
        if name not in cand_props:
            changes.append(
                CompatibilityChange(surface_id, "breaking", f"Removed public property {name} ({ptype})")
            )
        elif cand_props[name] != ptype:
            changes.append(
                CompatibilityChange(
                    surface_id,
                    "breaking",
                    f"Changed public property {name} type: {ptype} -> {cand_props[name]}",
                )
            )
    for name, ptype in cand_props.items():
        if name not in base_props:
            changes.append(
                CompatibilityChange(surface_id, "additive", f"Added public property {name} ({ptype})")
            )

    return changes


def _compare_route_list(
    surface_id: str,
    base_list: list[dict[str, Any]],
    cand_list: list[dict[str, Any]],
    key_fields: tuple[str, ...],
) -> list[CompatibilityChange]:
    changes: list[CompatibilityChange] = []
    base_map = {tuple(item[k] for k in key_fields): item for item in base_list}
    cand_map = {tuple(item[k] for k in key_fields): item for item in cand_list}
    for key, b_val in base_map.items():
        if key not in cand_map:
            changes.append(CompatibilityChange(surface_id, "breaking", f"Removed route {key}"))
        elif cand_map[key] != b_val:
            changes.append(
                CompatibilityChange(
                    surface_id, "breaking", f"Changed route metadata for {key}: {b_val} -> {cand_map[key]}"
                )
            )
    for key in cand_map:
        if key not in base_map:
            changes.append(CompatibilityChange(surface_id, "additive", f"Added route {key}"))
    return changes


def _compare_string_set(
    surface_id: str, label: str, base_items: list[str], cand_items: list[str]
) -> list[CompatibilityChange]:
    changes: list[CompatibilityChange] = []
    b_set = set(base_items)
    c_set = set(cand_items)
    for item in sorted(b_set - c_set):
        changes.append(CompatibilityChange(surface_id, "breaking", f"Removed {label}: {item}"))
    for item in sorted(c_set - b_set):
        changes.append(CompatibilityChange(surface_id, "additive", f"Added {label}: {item}"))
    return changes


def compare_baselines(
    baselines: dict[str, dict[str, Any]],
    candidate: dict[str, dict[str, Any]],
    inventory_surface_ids: set[str],
    *,
    ignore_additive_nuget_dependencies: bool = False,
) -> list[CompatibilityChange]:
    """Compare baseline snapshots against candidate snapshots.

    Every emitted change ``surface_id`` is validated against ``inventory_surface_ids``.
    """

    changes: list[CompatibilityChange] = []

    # 1. NuGet packages
    b_nuget = baselines["nuget-packages.json"]["surfaces"]
    c_nuget = candidate["nuget-packages.json"]["surfaces"]
    for sid in sorted(b_nuget.keys() | c_nuget.keys()):
        if sid not in c_nuget:
            changes.append(CompatibilityChange(sid, "breaking", f"Removed release package {sid}"))
        elif sid not in b_nuget:
            changes.append(CompatibilityChange(sid, "additive", f"Added release package {sid}"))
        else:
            changes.extend(
                _compare_nuget_surface(
                    sid,
                    b_nuget[sid],
                    c_nuget[sid],
                    ignore_additive_dependencies=ignore_additive_nuget_dependencies,
                )
            )

    # 2. REST generator
    b_rest = baselines["rest-generator.json"]["surfaces"]
    c_rest = candidate["rest-generator.json"]["surfaces"]
    # Attributes
    b_attrs = b_rest["rest-generator:attributes"]
    c_attrs = c_rest["rest-generator:attributes"]
    for name, b_val in b_attrs.items():
        if name not in c_attrs:
            changes.append(
                CompatibilityChange("rest-generator:attributes", "breaking", f"Removed attribute {name}")
            )
        else:
            b_ctors = set(b_val.get("constructors", []))
            c_ctors = set(c_attrs[name].get("constructors", []))
            if b_ctors - c_ctors:
                changes.append(
                    CompatibilityChange(
                        "rest-generator:attributes",
                        "breaking",
                        f"Removed constructors on {name}: {sorted(b_ctors - c_ctors)}",
                    )
                )
            if c_ctors - b_ctors:
                changes.append(
                    CompatibilityChange(
                        "rest-generator:attributes",
                        "additive",
                        f"Added constructors on {name}: {sorted(c_ctors - b_ctors)}",
                    )
                )
            b_props = {p["name"]: p["type"] for p in b_val.get("properties", [])}
            c_props = {p["name"]: p["type"] for p in c_attrs[name].get("properties", [])}
            for pname, ptype in b_props.items():
                if pname not in c_props or c_props[pname] != ptype:
                    changes.append(
                        CompatibilityChange(
                            "rest-generator:attributes",
                            "breaking",
                            f"Removed/changed property {name}.{pname}",
                        )
                    )
            for pname in c_props:
                if pname not in b_props:
                    changes.append(
                        CompatibilityChange(
                            "rest-generator:attributes",
                            "additive",
                            f"Added property {name}.{pname}",
                        )
                    )
    for name in c_attrs:
        if name not in b_attrs:
            changes.append(
                CompatibilityChange("rest-generator:attributes", "additive", f"Added attribute {name}")
            )

    # Enums
    b_enums = b_rest["rest-generator:enums"]
    c_enums = c_rest["rest-generator:enums"]
    for name, b_members in b_enums.items():
        if name not in c_enums:
            changes.append(CompatibilityChange("rest-generator:enums", "breaking", f"Removed enum {name}"))
        else:
            changes.extend(
                _compare_record_or_enum_surface(
                    "rest-generator:enums",
                    {"kind": "enum", "name": name, "members": b_members},
                    {"kind": "enum", "name": name, "members": c_enums[name]},
                )
            )
    for name in c_enums:
        if name not in b_enums:
            changes.append(CompatibilityChange("rest-generator:enums", "additive", f"Added enum {name}"))

    # Diagnostics
    b_diag_block = b_rest["rest-generator:diagnostics"]
    c_diag_block = c_rest["rest-generator:diagnostics"]
    if b_diag_block.get("minimum_sdk") != c_diag_block.get("minimum_sdk"):
        changes.append(
            CompatibilityChange(
                "rest-generator:diagnostics",
                "breaking",
                f"Minimum SDK floor changed: {b_diag_block.get('minimum_sdk')} -> {c_diag_block.get('minimum_sdk')}",
            )
        )
    b_diags = b_diag_block.get("diagnostics", {})
    c_diags = c_diag_block.get("diagnostics", {})
    for code, b_meta in b_diags.items():
        if code not in c_diags:
            changes.append(
                CompatibilityChange("rest-generator:diagnostics", "breaking", f"Removed diagnostic {code}")
            )
        elif c_diags[code] != b_meta:
            changes.append(
                CompatibilityChange(
                    "rest-generator:diagnostics",
                    "breaking",
                    f"Changed diagnostic {code}: {b_meta} -> {c_diags[code]}",
                )
            )
    for code in c_diags:
        if code not in b_diags:
            changes.append(
                CompatibilityChange("rest-generator:diagnostics", "additive", f"Added diagnostic {code}")
            )

    # Status link contract
    if b_rest["rest-generator:status-link-contract"] != c_rest["rest-generator:status-link-contract"]:
        changes.append(
            CompatibilityChange(
                "rest-generator:status-link-contract",
                "breaking",
                "Story 2.15 status-link contract changed from baseline.",
            )
        )

    # 3. HTTP endpoints, headers, Problem Details, OpenAPI
    b_http = baselines["http-endpoints.json"]["surfaces"]
    c_http = candidate["http-endpoints.json"]["surfaces"]
    changes.extend(
        _compare_route_list(
            "http:gateway-routes",
            b_http["http:gateway-routes"],
            c_http["http:gateway-routes"],
            ("method", "path"),
        )
    )
    changes.extend(
        _compare_route_list(
            "http:admin-routes",
            b_http["http:admin-routes"],
            c_http["http:admin-routes"],
            ("method", "path"),
        )
    )
    changes.extend(
        _compare_route_list(
            "http:domain-service-routes",
            b_http["http:domain-service-routes"],
            c_http["http:domain-service-routes"],
            ("route",),
        )
    )
    changes.extend(
        _compare_string_set(
            "http:domain-service-probes",
            "probe route",
            b_http["http:domain-service-probes"],
            c_http["http:domain-service-probes"],
        )
    )
    changes.extend(
        _compare_string_set(
            "http:headers",
            "X-Hexalith header",
            b_http["http:headers"]["custom_hexalith_headers"],
            c_http["http:headers"]["custom_hexalith_headers"],
        )
    )
    changes.extend(
        _compare_string_set(
            "http:headers",
            "standard protocol header",
            b_http["http:headers"]["standard_protocol_headers"],
            c_http["http:headers"]["standard_protocol_headers"],
        )
    )
    changes.extend(
        _compare_string_set(
            "http:problem-details",
            "Problem Details URI",
            b_http["http:problem-details"],
            c_http["http:problem-details"],
        )
    )
    if b_http["http:admin-openapi"] != c_http["http:admin-openapi"]:
        changes.append(
            CompatibilityChange(
                "http:admin-openapi",
                "breaking",
                f"Admin OpenAPI contract changed: {b_http['http:admin-openapi']} -> {c_http['http:admin-openapi']}",
            )
        )

    # 4. Wire envelopes, CloudEvents, Pub/Sub topics, SignalR
    b_wire = baselines["wire-envelopes.json"]["surfaces"]
    c_wire = candidate["wire-envelopes.json"]["surfaces"]
    for sid in sorted(b_wire.keys() | c_wire.keys()):
        if sid not in c_wire:
            changes.append(CompatibilityChange(sid, "breaking", f"Removed wire surface {sid}"))
            continue
        if sid not in b_wire:
            changes.append(CompatibilityChange(sid, "additive", f"Added wire surface {sid}"))
            continue
        if sid in ("wire:cloudevents", "wire:pubsub-topics"):
            if b_wire[sid] != c_wire[sid]:
                changes.append(
                    CompatibilityChange(
                        sid, "breaking", f"Wire contract changed: {b_wire[sid]} -> {c_wire[sid]}"
                    )
                )
        elif sid == "wire:signalr":
            bs, cs = b_wire[sid], c_wire[sid]
            if bs["hub_path"] != cs["hub_path"]:
                changes.append(
                    CompatibilityChange(sid, "breaking", f"Hub path changed: {bs['hub_path']} -> {cs['hub_path']}")
                )
            if bs["metadata_ceilings"] != cs["metadata_ceilings"]:
                changes.append(
                    CompatibilityChange(
                        sid,
                        "breaking",
                        f"SignalR metadata ceilings changed: {bs['metadata_ceilings']} -> {cs['metadata_ceilings']}",
                    )
                )
            for list_key in ("hub_methods", "client_methods"):
                b_methods = {(m["name"], m["parameters"]): m["return_type"] for m in bs[list_key]}
                c_methods = {(m["name"], m["parameters"]): m["return_type"] for m in cs[list_key]}
                for k, ret in b_methods.items():
                    if k not in c_methods or c_methods[k] != ret:
                        changes.append(
                            CompatibilityChange(sid, "breaking", f"Removed/changed SignalR {list_key} {k}")
                        )
                for k in c_methods:
                    if k not in b_methods:
                        changes.append(
                            CompatibilityChange(sid, "additive", f"Added SignalR {list_key} {k}")
                        )
        else:
            changes.extend(_compare_record_or_enum_surface(sid, b_wire[sid], c_wire[sid]))

    # 5. DAPR actors
    b_actors = baselines["dapr-actors.json"]["surfaces"]
    c_actors = candidate["dapr-actors.json"]["surfaces"]
    for sid in sorted(b_actors.keys() | c_actors.keys()):
        if sid not in c_actors:
            changes.append(CompatibilityChange(sid, "breaking", f"Removed DAPR actor interface {sid}"))
            continue
        if sid not in b_actors:
            changes.append(CompatibilityChange(sid, "additive", f"Added DAPR actor interface {sid}"))
            continue
        b_methods = {(m["name"], m["parameters"]): m["return_type"] for m in b_actors[sid]["methods"]}
        c_methods = {(m["name"], m["parameters"]): m["return_type"] for m in c_actors[sid]["methods"]}
        for k, ret in b_methods.items():
            if k not in c_methods or c_methods[k] != ret:
                changes.append(
                    CompatibilityChange(
                        sid,
                        "breaking",
                        f"Removed/changed method {k[0]}({k[1]}) -> {ret} on {sid}",
                    )
                )
        for k in c_methods:
            if k not in b_methods:
                changes.append(
                    CompatibilityChange(
                        sid, "additive", f"Added method {k[0]}({k[1]}) on {sid}"
                    )
                )

    # 6. [Obsolete(..., true)] source-breaking escalation check
    b_obs_list = baselines.get("obsolete-symbols.json", {}).get("surfaces", {}).get("obsolete-symbols", [])
    c_obs_list = candidate.get("obsolete-symbols.json", {}).get("surfaces", {}).get("obsolete-symbols", [])
    b_obs_by_key = {(item["package_id"], item["symbol"]): bool(item.get("is_error")) for item in b_obs_list}
    for item in c_obs_list:
        key = (item["package_id"], item["symbol"])
        if item.get("is_error") and not b_obs_by_key.get(key, False):
            changes.append(
                CompatibilityChange(
                    f"api:{item['package_id']}",
                    "breaking",
                    f"Source-breaking [Obsolete(..., true)] added or escalated on {item['symbol']}",
                )
            )

    # Cross-check: every emitted surface_id MUST exist in the canonical inventory!
    unknown_emitted = sorted({c.surface_id for c in changes if c.surface_id not in inventory_surface_ids})
    if unknown_emitted:
        raise ValueError(
            "Comparator emitted surface_ids absent from inventory: " + ", ".join(unknown_emitted)
        )

    return changes


# ---------------------------------------------------------------------------
# Breaking-Change Proposal & Deprecation Registry Policy Engine (AC2)
# ---------------------------------------------------------------------------


def validate_proposal_registry(
    registry: dict[str, Any],
    inventory_surface_ids: set[str],
    obsolete_symbols: list[dict[str, Any]],
) -> list[str]:
    """Validate schema, surface IDs, non-waiver rules, forbidden shortcuts, and deprecations."""

    errors: list[str] = []
    if registry.get("baseline_tag") != BASELINE_TAG or registry.get("baseline_commit") != BASELINE_COMMIT:
        errors.append(f"Proposal registry must be anchored to {BASELINE_TAG} ({BASELINE_COMMIT}).")
    if registry.get("schema_version") != 1:
        errors.append("Breaking-change proposal registry must declare schema_version: 1.")

    proposals = registry.get("proposals")
    if not isinstance(proposals, list):
        errors.append("Registry 'proposals' must be a list.")
        proposals = []

    seen_proposal_ids: set[str] = set()
    for idx, proposal in enumerate(proposals, start=1):
        if not isinstance(proposal, dict):
            errors.append(f"Proposal #{idx} must be an object.")
            continue
        pid = proposal.get("proposal_id")
        if not isinstance(pid, str) or not pid.strip():
            errors.append(f"Proposal #{idx} must declare a non-empty string 'proposal_id'.")
            pid = f"#{idx}"
        elif pid in seen_proposal_ids:
            errors.append(f"Duplicate proposal_id in registry: {pid}")
        else:
            seen_proposal_ids.add(pid)

        # Reject any waiver attempts
        for key in FORBIDDEN_WAIVER_KEYS:
            if key in proposal and proposal[key] not in (False, None):
                errors.append(f"Proposal {pid} attempts forbidden waiver via '{key}'.")

        target_major = proposal.get("target_major")
        if not isinstance(target_major, int) or isinstance(target_major, bool) or target_major <= 0:
            errors.append(f"Proposal {pid} must specify a positive integer 'target_major'.")

        status = proposal.get("status")
        if status not in ("draft", "approved"):
            errors.append(f"Proposal {pid} has invalid status {status!r}; expected 'draft' or 'approved'.")

        affected = proposal.get("affected_surface_ids")
        if not isinstance(affected, list) or not affected or not all(isinstance(s, str) and s for s in affected):
            errors.append(f"Proposal {pid} must declare a non-empty list of 'affected_surface_ids'.")
        else:
            unknown = sorted(s for s in affected if s not in inventory_surface_ids)
            if unknown:
                errors.append(
                    f"Proposal {pid} references unknown affected_surface_ids: " + ", ".join(unknown)
                )

        migration_path = proposal.get("migration_path")
        if not isinstance(migration_path, str) or not migration_path.strip():
            errors.append(f"Proposal {pid} must declare a non-empty 'migration_path'.")
        else:
            lower_mig = migration_path.casefold()
            for forbidden in FORBIDDEN_AC4_MIGRATION_PATTERNS:
                if forbidden in lower_mig:
                    errors.append(f"Proposal {pid} references forbidden migration shortcut: {forbidden}")

        if status == "approved":
            pr_url = proposal.get("approval_pr_url")
            if not isinstance(pr_url, str) or not _GITHUB_PR_RE.fullmatch(pr_url.strip()):
                errors.append(
                    f"Approved proposal {pid} must specify a valid GitHub PR URL in 'approval_pr_url'."
                )
            if proposal.get("preserves_inventory") is not True or proposal.get("preserves_evidence") is not True:
                errors.append(
                    f"Approved proposal {pid} must explicitly assert preserves_inventory=true and preserves_evidence=true."
                )

    # Validate deprecation entries cover every [Obsolete] symbol with replacement + migration_path
    deprecations = registry.get("deprecations")
    if not isinstance(deprecations, list):
        errors.append("Registry 'deprecations' must be a list.")
        deprecations = []

    dep_by_symbol: dict[str, dict[str, Any]] = {}
    for idx, entry in enumerate(deprecations, start=1):
        if not isinstance(entry, dict):
            errors.append(f"Deprecation entry #{idx} must be an object.")
            continue
        sym = entry.get("symbol")
        if not isinstance(sym, str) or not sym.strip():
            errors.append(f"Deprecation entry #{idx} must declare a non-empty 'symbol'.")
            continue
        replacement = entry.get("replacement")
        migration_path = entry.get("migration_path")
        if not isinstance(replacement, str) or not replacement.strip():
            errors.append(f"Deprecation entry for {sym} must declare a non-empty 'replacement'.")
        if not isinstance(migration_path, str) or not migration_path.strip():
            errors.append(f"Deprecation entry for {sym} must declare a non-empty 'migration_path'.")
        dep_by_symbol[sym] = entry

    for obs in obsolete_symbols:
        sym = obs["symbol"]
        if sym not in dep_by_symbol:
            errors.append(
                f"[Obsolete] symbol {sym} ({obs['package_id']}, {obs['file']}) is missing from "
                "breaking-change-proposals/registry.json deprecations with replacement and migration_path."
            )

    return errors


def find_approved_proposals_for_surfaces(
    registry: dict[str, Any],
    candidate_version: str,
    surface_ids: set[str],
    baseline_version: str = BASELINE_VERSION,
) -> tuple[list[str], list[str]]:
    """Return ``(authorized_proposal_ids, policy_errors)`` for breaking ``surface_ids``."""

    require_supported_version(baseline_version)
    require_supported_version(candidate_version)
    if not surface_ids:
        return [], []

    base_ver = SemVer.parse(baseline_version)
    cand_ver = SemVer.parse(candidate_version)
    errors: list[str] = []

    if cand_ver.major <= base_ver.major:
        errors.append(
            f"Incompatible changes on {sorted(surface_ids)} are forbidden on non-major release "
            f"{candidate_version} (baseline {baseline_version}); a SemVer-major bump and approved "
            "proposal are required."
        )
        return [], errors

    covered: set[str] = set()
    used_proposals: list[str] = []
    for proposal in registry.get("proposals", []):
        if not isinstance(proposal, dict) or proposal.get("status") != "approved":
            continue
        target_major = proposal.get("target_major")
        if (
            not isinstance(target_major, int)
            or isinstance(target_major, bool)
            or not (base_ver.major < target_major <= cand_ver.major)
        ):
            continue
        affected = set(proposal.get("affected_surface_ids", []))
        matched = affected & surface_ids
        if matched:
            covered.update(matched)
            used_proposals.append(str(proposal["proposal_id"]))

    uncovered = sorted(surface_ids - covered)
    if uncovered:
        major_range = (
            f"major {cand_ver.major}"
            if cand_ver.major == base_ver.major + 1
            else f"major {base_ver.major + 1}..{cand_ver.major}"
        )
        errors.append(
            f"Breaking changes on SemVer-major {candidate_version} lack an approved proposal "
            f"targeting {major_range} for surfaces: {', '.join(uncovered)}"
        )

    return sorted(set(used_proposals)), errors


# ---------------------------------------------------------------------------
# AC4 Pre-Implementation Dapr/Platform Classification & Guard (F10)
# ---------------------------------------------------------------------------


def _extract_lookup_source_literals(query_service_clean: str) -> list[str]:
    """General LookupSource string literal extraction (not a hardcoded 2-value regex)."""

    literals: set[str] = set()
    # 1. Explicit LookupSource = "..." assignments or named args
    for m in re.finditer(r'LookupSource\s*[:=]\s*"([^"]+)"', query_service_clean):
        literals.add(m.group(1))
    # 2. Positional 9th argument (index 8) in `new DaprActorInstanceState(...)`
    for m in re.finditer(r"\bnew\s+DaprActorInstanceState\s*\(", query_service_clean):
        p_start = query_service_clean.index("(", m.start())
        p_end = find_matching_delimiter(query_service_clean, p_start, "(", ")")
        args = split_top_level(query_service_clean[p_start + 1 : p_end], ",")
        if len(args) >= 9:
            arg_expr = args[8]
            for s in re.findall(r'"([^"]+)"', arg_expr):
                literals.add(s)
    return sorted(literals)


def extract_ac4_live_state(repo_root: pathlib.Path) -> dict[str, Any]:
    """Inspect live source for the three AC4 Dapr/Platform ownership surfaces."""

    # 1. TestEnvironmentStreamReader
    sr_path = repo_root / "src/Hexalith.EventStore.Testing.Integration/TestEnvironmentStreamReader.cs"
    sr_csproj = repo_root / "src/Hexalith.EventStore.Testing.Integration/Hexalith.EventStore.Testing.Integration.csproj"
    sr_clean = strip_csharp_comments(sr_path.read_text(encoding="utf-8"))
    sr_csproj_text = sr_csproj.read_text(encoding="utf-8")

    sig_m = re.search(
        r"public\s+static\s+async\s+(Task<[^>]+>)\s+(ReadStoredStreamAsync)\s*\(([^)]+)\)",
        sr_clean,
    )
    signature = (
        f"public static async {_normalize_whitespace(sig_m.group(1))} "
        f"{sig_m.group(2)}({_normalize_whitespace(sig_m.group(3))})"
        if sig_m
        else ""
    )
    endpoint_m = re.search(r'descriptor\.GetEndpoint\([^,]+,\s*[^,]+,\s*"([^"]+)"\)', sr_clean)
    endpoint_name = endpoint_m.group(1) if endpoint_m else None
    uses_redis_pkg = 'PackageReference Include="StackExchange.Redis"' in sr_csproj_text
    uses_redis_code = "StackExchange.Redis" in sr_clean or "ConnectionMultiplexer" in sr_clean
    scans_actor_keys = "||AggregateActor||" in sr_clean and "KeysAsync" in sr_clean

    # 2. Descriptor & endpoint/credential bindings (including TestEnvironmentDescriptorReader)
    desc_path = repo_root / "src/Hexalith.EventStore.Testing/TestEnvironmentDescriptor.cs"
    reader_path = repo_root / "src/Hexalith.EventStore.Testing/TestEnvironmentDescriptorReader.cs"
    creds_path = repo_root / "src/Hexalith.EventStore.Testing/TestEnvironmentEndpointCredentials.cs"
    ep_path = repo_root / "src/Hexalith.EventStore.Testing.Integration/TestEnvironmentEndpoint.cs"

    desc_clean = strip_csharp_comments(desc_path.read_text(encoding="utf-8"))
    reader_clean = strip_csharp_comments(reader_path.read_text(encoding="utf-8"))
    creds_clean = strip_csharp_comments(creds_path.read_text(encoding="utf-8"))
    ep_clean = strip_csharp_comments(ep_path.read_text(encoding="utf-8"))

    schema_m = re.search(r'public\s+const\s+string\s+DescriptorSchema\s*=\s*"([^"]+)"', reader_clean)
    policy_m = re.search(r'public\s+const\s+string\s+PolicyId\s*=\s*"([^"]+)"', reader_clean)
    cred_schema_m = re.search(r'internal\s+const\s+string\s+Schema\s*=\s*"([^"]+)"', creds_clean)
    cred_file_m = re.search(r'internal\s+const\s+string\s+FileName\s*=\s*"([^"]+)"', creds_clean)
    cred_env_m = re.search(r'internal\s+const\s+string\s+EnvironmentVariable\s*=\s*"([^"]+)"', creds_clean)

    hxt_codes = sorted(
        set(re.findall(r"HXT[0-9]{3}", reader_clean + "\n" + desc_clean + "\n" + creds_clean))
    )

    desc_methods: list[str] = []
    for src_text, owner in ((reader_clean, "TestEnvironmentDescriptorReader"), (desc_clean, "TestEnvironmentDescriptor")):
        for m in re.finditer(
            r"\bpublic\s+(?:static\s+)?(TestEnvironmentDescriptor|Uri|HttpClient)\s+(\w+)\s*\(",
            src_text,
        ):
            p_start = src_text.index("(", m.start())
            p_end = find_matching_delimiter(src_text, p_start, "(", ")")
            desc_methods.append(
                f"{owner}.{m.group(2)}({_normalize_whitespace(src_text[p_start + 1 : p_end])}) -> {m.group(1)}"
            )
    desc_methods.sort()

    ep_contract = _extract_record_or_enum_contract(ep_path, "TestEnvironmentEndpoint")

    # 3. Admin actor lookup
    state_path = repo_root / "src/Hexalith.EventStore.Admin.Abstractions/Models/Dapr/DaprActorInstanceState.cs"
    status_path = repo_root / "src/Hexalith.EventStore.Admin.Abstractions/Models/Dapr/DaprActorLookupStatus.cs"
    query_svc_path = repo_root / "src/Hexalith.EventStore.Admin.Server/Services/DaprInfrastructureQueryService.cs"

    state_clean = strip_csharp_comments(state_path.read_text(encoding="utf-8"))
    query_clean = strip_csharp_comments(query_svc_path.read_text(encoding="utf-8"))

    default_source_m = re.search(r'string\s+LookupSource\s*=\s*"([^"]+)"', state_clean)
    lookup_sources = _extract_lookup_source_literals(query_clean)
    if default_source_m and default_source_m.group(1) not in lookup_sources:
        lookup_sources = sorted(set(lookup_sources) | {default_source_m.group(1)})

    has_private_actor_key_fallback = (
        "ComposeActorStateKey" in query_clean and "GetStateAsync" in query_clean
    )
    status_enum = _extract_record_or_enum_contract(status_path, "DaprActorLookupStatus")
    state_record = _extract_record_or_enum_contract(state_path, "DaprActorInstanceState")

    return {
        "ac4-stream-reader": {
            "signature": signature,
            "endpoint_name": endpoint_name,
            "uses_stackexchange_redis": uses_redis_pkg or uses_redis_code,
            "uses_stackexchange_redis_package": uses_redis_pkg,
            "scans_actor_keys": scans_actor_keys,
        },
        "ac4-descriptor-bindings": {
            "descriptor_schema": schema_m.group(1) if schema_m else None,
            "policy_id": policy_m.group(1) if policy_m else None,
            "endpoint_credentials_schema": cred_schema_m.group(1) if cred_schema_m else None,
            "endpoint_credentials_file": cred_file_m.group(1) if cred_file_m else None,
            "endpoint_credentials_env_var": cred_env_m.group(1) if cred_env_m else None,
            "error_codes": hxt_codes,
            "public_methods": desc_methods,
            "test_environment_endpoint_record": ep_contract,
        },
        "ac4-admin-actor-lookup": {
            "default_lookup_source": default_source_m.group(1) if default_source_m else None,
            "emitted_lookup_sources": lookup_sources,
            "has_private_actor_key_fallback": has_private_actor_key_fallback,
            "lookup_status_enum": status_enum["members"],
            "instance_state_record": state_record,
        },
    }


def validate_ac4_classification(
    repo_root: pathlib.Path,
    classification: dict[str, Any],
    registry: dict[str, Any],
    candidate_version: str,
    live_state: dict[str, Any] | None = None,
) -> dict[str, Any]:
    """Validate AC4 pre-implementation classification and enforce fail-closed migration guards."""

    require_supported_version(candidate_version)
    errors: list[str] = []
    if (
        classification.get("baseline_version") != BASELINE_VERSION
        or classification.get("baseline_tag") != BASELINE_TAG
        or classification.get("baseline_commit") != BASELINE_COMMIT
    ):
        errors.append(
            f"AC4 classification must be anchored to {BASELINE_TAG} ({BASELINE_COMMIT})."
        )

    surfaces = classification.get("surfaces")
    required_ac4_ids = ("ac4-stream-reader", "ac4-descriptor-bindings", "ac4-admin-actor-lookup")
    if not isinstance(surfaces, dict):
        return {"status": "fail", "errors": ["AC4 classification 'surfaces' must be an object."], "deltas": []}

    for sid in required_ac4_ids:
        if sid not in surfaces:
            errors.append(f"AC4 classification omits required surface {sid}.")

    if live_state is None:
        live_state = extract_ac4_live_state(repo_root)

    deltas: list[dict[str, Any]] = []
    per_surface_status: dict[str, str] = {}

    for sid in required_ac4_ids:
        entry = surfaces.get(sid)
        if not isinstance(entry, dict):
            continue
        declared_status = entry.get("status")
        if declared_status not in ("blocked-unresolved", "migrated-approved"):
            errors.append(
                f"AC4 surface {sid} has invalid status {declared_status!r}; "
                "expected 'blocked-unresolved' or 'migrated-approved'."
            )

        forbidden = set(entry.get("forbidden_migration_patterns", []))
        missing_forbidden = sorted(FORBIDDEN_AC4_MIGRATION_PATTERNS - forbidden)
        if missing_forbidden:
            errors.append(
                f"AC4 surface {sid} omits forbidden_migration_patterns: {', '.join(missing_forbidden)}"
            )

        baseline_snapshot = entry.get("baseline_snapshot")
        if not isinstance(baseline_snapshot, dict):
            errors.append(f"AC4 surface {sid} is missing 'baseline_snapshot'.")
            continue

        # Direct silent-tcp-reinterpretation guard (F10):
        if sid == "ac4-stream-reader":
            sr_live = live_state[sid]
            if sr_live.get("endpoint_name") == "tcp" and not sr_live.get("uses_stackexchange_redis"):
                errors.append(
                    "AC4 forbidden migration shortcut detected on ac4-stream-reader "
                    "(silent-endpoint-reinterpretation): endpoint_name=='tcp' with "
                    "uses_stackexchange_redis==False silently reinterprets a Redis TCP binding."
                )

        # Compute exact delta between the baseline snapshot and live source state
        surface_deltas: list[str] = []
        live = live_state[sid]
        for key, base_val in baseline_snapshot.items():
            if live.get(key) != base_val:
                surface_deltas.append(f"{key}: {base_val!r} -> {live.get(key)!r}")
        for key in live:
            if key not in baseline_snapshot:
                surface_deltas.append(f"unexpected live key {key}")

        if surface_deltas:
            deltas.append({"surface_id": sid, "changes": surface_deltas})

        # Only unchanged migrations already approved at the pinned release can use
        # historical evidence. A new delta always needs a post-baseline proposal.
        if declared_status == "migrated-approved":
            approval = entry.get("baseline_approval_id")
            if not surface_deltas and approval:
                approved = entry.get("approved_proposal_id") == approval and any(
                    proposal.get("proposal_id") == approval
                    and proposal.get("status") == "approved"
                    and isinstance(proposal.get("target_major"), int)
                    and 0 < proposal["target_major"] <= SemVer.parse(BASELINE_VERSION).major
                    and sid in proposal.get("affected_surface_ids", [])
                    for proposal in registry.get("proposals", []) if isinstance(proposal, dict)
                )
                prop_errors = [] if approved else [f"Missing baseline approval {approval} for {sid}."]
            else:
                _, prop_errors = find_approved_proposals_for_surfaces(
                    registry, candidate_version, {sid}
                )
            legacy_still_present: list[str] = []
            if sid == "ac4-stream-reader":
                if live.get("uses_stackexchange_redis"):
                    legacy_still_present.append("uses_stackexchange_redis is still True")
                if live.get("scans_actor_keys"):
                    legacy_still_present.append("scans_actor_keys is still True")
            elif sid == "ac4-admin-actor-lookup":
                if live.get("has_private_actor_key_fallback"):
                    legacy_still_present.append("has_private_actor_key_fallback is still True")

            if prop_errors:
                errors.append(
                    f"AC4 surface {sid} declares status='migrated-approved' without an approved "
                    f"SemVer-major proposal for {candidate_version}: " + "; ".join(prop_errors)
                )
            if legacy_still_present:
                errors.append(
                    f"AC4 surface {sid} declares status='migrated-approved' while forbidden legacy "
                    f"implementation remains active: {', '.join(legacy_still_present)}"
                )
            if not prop_errors and not legacy_still_present:
                per_surface_status[sid] = "migrated-approved"
            else:
                per_surface_status[sid] = "fail"
        else:
            if surface_deltas:
                _, prop_errors = find_approved_proposals_for_surfaces(
                    registry, candidate_version, {sid}
                )
                if prop_errors:
                    errors.append(
                        f"AC4 surface {sid} changed while status='blocked-unresolved': "
                        + "; ".join(surface_deltas)
                        + " | "
                        + "; ".join(prop_errors)
                    )
                else:
                    errors.append(
                        f"AC4 surface {sid} changed while classification status is still "
                        "'blocked-unresolved'; update classification to 'migrated-approved' "
                        "alongside the approved SemVer-major proposal."
                    )
            per_surface_status[sid] = "classified-blocked-unresolved"

    overall_status = (
        "fail"
        if errors
        else (
            "migrated-approved"
            if all(v == "migrated-approved" for v in per_surface_status.values())
            else "classified-blocked-unresolved"
        )
    )
    return {
        "status": overall_status,
        "surfaces": per_surface_status,
        "deltas": deltas,
        "errors": errors,
    }


# ---------------------------------------------------------------------------
# End-to-End Evaluation Entry Point
# ---------------------------------------------------------------------------


def evaluate_compatibility(
    repo_root: pathlib.Path,
    candidate_version: str,
    *,
    package_directory: pathlib.Path | None = None,
    baseline_package_directory: pathlib.Path | None = None,
    inventory_path: pathlib.Path | None = None,
    baselines_dir: pathlib.Path | None = None,
    ac4_path: pathlib.Path | None = None,
    registry_path: pathlib.Path | None = None,
) -> dict[str, Any]:
    """Run full non-assembly public-surface compatibility evaluation and policy enforcement."""

    require_supported_version(candidate_version)
    repo_root = repo_root.resolve()
    inv_path = (inventory_path or repo_root / INVENTORY_RELATIVE_PATH).resolve()
    base_dir = (baselines_dir or repo_root / BASELINES_RELATIVE_DIR).resolve()
    ac4_file = (ac4_path or repo_root / AC4_CLASSIFICATION_RELATIVE_PATH).resolve()
    reg_file = (registry_path or repo_root / PROPOSAL_REGISTRY_RELATIVE_PATH).resolve()

    inventory = _load_json(inv_path)
    baselines = load_baselines(base_dir)
    ac4_classification = _load_json(ac4_file)
    registry = _load_json(reg_file)

    if baseline_package_directory is not None:
        baselines["nuget-packages.json"] = {
            **baselines["nuget-packages.json"],
            "surfaces": extract_nuget_packages(
                repo_root, baseline_package_directory, expected_version=BASELINE_VERSION
            ),
        }

    candidate_snapshots = extract_all_non_assembly_surfaces(
        repo_root, package_directory, expected_version=candidate_version
    )

    errors: list[str] = []
    errors.extend(
        validate_inventory(
            repo_root, inventory, baselines, candidate_snapshots, ac4_classification, registry
        )
    )

    declared_surface_ids = set(inventory.get("surface_ids", []))
    obsolete_symbols = candidate_snapshots["obsolete-symbols.json"]["surfaces"]["obsolete-symbols"]
    errors.extend(validate_proposal_registry(registry, declared_surface_ids, obsolete_symbols))

    ignore_additive_nuget_deps = (
        package_directory is not None and baseline_package_directory is None
    )
    changes: list[CompatibilityChange] = []
    if not errors:
        changes = compare_baselines(
            baselines,
            candidate_snapshots,
            declared_surface_ids,
            ignore_additive_nuget_dependencies=ignore_additive_nuget_deps,
        )

    breaking_changes = [c for c in changes if c.classification == "breaking"]
    additive_changes = [c for c in changes if c.classification == "additive"]
    breaking_surface_ids = {c.surface_id for c in breaking_changes}

    authorized_proposals, semver_errors = find_approved_proposals_for_surfaces(
        registry, candidate_version, breaking_surface_ids
    )
    errors.extend(semver_errors)

    ac4_report = validate_ac4_classification(
        repo_root, ac4_classification, registry, candidate_version
    )
    errors.extend(ac4_report["errors"])

    return {
        "status": "pass" if not errors else "fail",
        "baselineVersion": BASELINE_VERSION,
        "baselineTag": BASELINE_TAG,
        "baselineCommit": BASELINE_COMMIT,
        "candidateVersion": candidate_version,
        "inventorySha256": _sha256_bytes(inv_path.read_bytes()),
        "registrySha256": _sha256_bytes(reg_file.read_bytes()),
        "ac4ClassificationSha256": _sha256_bytes(ac4_file.read_bytes()),
        "surfaceCount": len(declared_surface_ids),
        "obsoleteSymbolCount": len(obsolete_symbols),
        "additiveChanges": [
            {"surfaceId": c.surface_id, "detail": c.detail} for c in additive_changes
        ],
        "breakingChanges": [
            {"surfaceId": c.surface_id, "detail": c.detail} for c in breaking_changes
        ],
        "authorizedProposals": authorized_proposals,
        "ac4": ac4_report,
        "errors": errors,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="command", required=True)

    gen = subparsers.add_parser("generate-baselines", help=f"Generate deterministic {BASELINE_TAG} baselines via git archive.")
    gen.add_argument("--repository-root", type=pathlib.Path, default=ROOT)
    gen.add_argument("--output-dir", type=pathlib.Path)

    check = subparsers.add_parser("check", help=f"Evaluate public-surface compatibility against {BASELINE_TAG} baselines.")
    check.add_argument("candidate_version")
    check.add_argument("--repository-root", type=pathlib.Path, default=ROOT)
    check.add_argument("--package-directory", type=pathlib.Path)
    check.add_argument("--baseline-package-directory", type=pathlib.Path)
    check.add_argument("--report", type=pathlib.Path)

    args = parser.parse_args(argv)
    repo_root = args.repository_root.resolve()

    if args.command == "generate-baselines":
        out_dir = (args.output_dir or repo_root / BASELINES_RELATIVE_DIR).resolve()
        generate_baselines_from_git_tag(
            repo_root, out_dir,
            classification_path=None if args.output_dir else repo_root / AC4_CLASSIFICATION_RELATIVE_PATH,
        )
        print(f"Generated {BASELINE_TAG} baselines in {out_dir}")
        return 0

    report = evaluate_compatibility(
        repo_root,
        args.candidate_version,
        package_directory=args.package_directory,
        baseline_package_directory=args.baseline_package_directory,
    )
    if args.report:
        _write_json(args.report.resolve(), report)
    if report["status"] != "pass":
        for err in report["errors"]:
            print(f"public-surface-compatibility ERROR: {err}", file=sys.stderr)
        return 1
    print(
        f"Public-surface compatibility PASS ({report['surfaceCount']} surfaces, "
        f"{len(report['additiveChanges'])} additive, {len(report['breakingChanges'])} breaking, "
        f"AC4={report['ac4']['status']})"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
