#!/usr/bin/env python3
"""Validate and render immutable production container image identities for Hexalith.EventStore.

Enforces AD-9, AD-11, AD-12, AD-22, and Story 7.9 across:
  - canonical image matrix inventory and live repository project/runtime-lock parity;
  - retained raw-byte OCI index/child/config provenance verification against ReleaseIdentity;
  - Docker Compose, Kubernetes/Helm, and Azure Container Apps production overlays;
  - runtime image-ID conformance readback and deployment record binding;
  - immutable rollback validation with compatibility posture and post-rollout verification;
  - deployment and getting-started documentation scans.

This tool validates evidence and overlays only. It never publishes to a registry,
mutates cluster workloads, retags historical releases, or grants external authority.
"""

from __future__ import annotations

import argparse
from copy import deepcopy
from dataclasses import dataclass
import datetime as dt
import hashlib
import json
from pathlib import Path
import re
import stat
import sys
import xml.etree.ElementTree as ET


def _import_yaml():
    try:
        import yaml
    except ModuleNotFoundError as error:
        raise ImagePolicyError("yaml", "dependency-missing", "PyYAML 6+ is required for YAML matrix and overlay commands.") from error
    return yaml


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_MATRIX = ROOT / "deploy/immutable-image-matrix.yaml"

OCI_INDEX_MEDIA_TYPE = "application/vnd.oci.image.index.v1+json"
OCI_MANIFEST_MEDIA_TYPE = "application/vnd.oci.image.manifest.v1+json"
OCI_CONFIG_MEDIA_TYPE = "application/vnd.oci.image.config.v1+json"
OCI_LAYER_MEDIA_TYPES = frozenset({
    "application/vnd.oci.image.layer.v1.tar",
    "application/vnd.oci.image.layer.v1.tar+gzip",
    "application/vnd.oci.image.layer.v1.tar+zstd",
    "application/vnd.oci.image.layer.nondistributable.v1.tar",
    "application/vnd.oci.image.layer.nondistributable.v1.tar+gzip",
    "application/vnd.oci.image.layer.nondistributable.v1.tar+zstd",
    "application/vnd.docker.image.rootfs.diff.tar.gzip",
    "application/vnd.docker.image.rootfs.foreign.diff.tar.gzip",
})

CANONICAL_REPO_URL = "https://github.com/Hexalith/Hexalith.EventStore"
CANONICAL_REPO_SLUG = "Hexalith/Hexalith.EventStore"
LIFECYCLE_STATES = ("prepared", "externally_authorized", "deployed", "verified")
ALLOWED_CATEGORIES = frozenset({
    "eventstore-released",
    "eventstore-unreleased",
    "sample-non-production",
    "dev-only-excluded",
    "externalized-workload",
    "dapr-sidecar",
    "dapr-control-plane",
    "secret-store",
    "data-store",
    "broker",
    "identity-provider",
})
ALLOWED_POSTURES = frozenset({
    "release-identity-digest-required",
    "pinned-third-party-digest-required",
    "externalized-platform-contract",
    "blocked-unreleased",
    "excluded-non-production",
})
WORKLOAD_KEYS = frozenset({
    "id",
    "category",
    "projectPath",
    "hexalithPublishContainer",
    "ad22IdentityMapping",
    "appHostScope",
    "publishBindings",
    "repository",
    "owningReleaseSource",
    "platformRequirements",
    "provenanceAuthority",
    "allowedStagingIdentity",
    "productionPosture",
    "requiredProductionDigest",
    "pinnedChildren",
    "updateOwner",
    "verificationSource",
    "externalizationContract",
})
POLICY_KEYS = frozenset({
    "approvedRegistries",
    "rejectedEventStoreReleases",
    "requiredEventStorePlatforms",
    "expectedReleaseCodec",
    "externalAuthorityStatus",
    "openBaoSecurityFloor",
    "runtimeLockSource",
    "releasePackagesManifest",
    "lifecycleStates",
})

MAX_JSON_BYTES = 2 * 1024 * 1024
MAX_JSON_DEPTH = 32

SHA256_HEX_RE = re.compile(r"^[0-9a-f]{64}$")
SHA256_DIGEST_RE = re.compile(r"^sha256:([0-9a-f]{64})$")
GIT_SHA_RE = re.compile(r"^[0-9a-f]{40}$")
SEMVER_RE = re.compile(
    r"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)"
    r"(-((0|[1-9][0-9]*)|[0-9]*[A-Za-z-][0-9A-Za-z-]*)"
    r"(\.((0|[1-9][0-9]*)|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*)?$"
)
RFC3339_UTC_SECOND_RE = re.compile(
    r"^(?!0000)[0-9]{4}-(0[1-9]|1[0-2])-(0[1-9]|[12][0-9]|3[01])"
    r"T([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9]Z$"
)
SAFE_REL_PATH_RE = re.compile(r"^[A-Za-z0-9_.@/-]+$")
REGISTRY_SEGMENT_RE = re.compile(r"^[a-z0-9]+(?:[._-][a-z0-9]+)*(?:\.[a-z0-9]+(?:[._-][a-z0-9]+)*)+(?::[0-9]+)?$")
REPO_SEGMENT_RE = re.compile(r"^[a-z0-9]+(?:[._-][a-z0-9]+)*$")
STRICT_DIGEST_REF_RE = re.compile(
    r"^(?P<repository>(?P<registry>[a-z0-9]+(?:[._-][a-z0-9]+)*(?:\.[a-z0-9]+(?:[._-][a-z0-9]+)*)+(?::[0-9]+)?)"
    r"(?:/[a-z0-9]+(?:[._-][a-z0-9]+)*)+)@(?P<digest>sha256:[0-9a-f]{64})$"
)
UNRESOLVED_VAR_RE = re.compile(r"(\$\{[^}]*\}|\{\{[^}]*\}\}|\$\([^)]*\)|\{env:[^}]*\}|<[A-Za-z0-9_.-]+>)")
SECRET_REDACTION_RE = re.compile(
    r"(?:"
    r"\bhv[sbr]\.[A-Za-z0-9_-]{8,}\b|"
    r"\beyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b|"
    r"-----BEGIN\s+(?:[A-Z0-9 ]+\s+)?PRIVATE KEY-----|"
    r"(?:postgres(?:ql)?|amqps?|rediss?|https?)://[^/\s:@]+:[^/\s@]+@|"
    r"(?:Bearer|Basic)\s+[A-Za-z0-9._~+/=-]{8,}"
    r")",
    re.IGNORECASE,
)

# Service-name aliases observed in Compose/Kubernetes overlays mapped to canonical matrix IDs.
SERVICE_ALIASES = {
    "placement": "dapr-placement",
    "scheduler": "dapr-scheduler",
    "sentry": "dapr-sentry",
    "operator": "dapr-operator",
    "injector": "dapr-injector",
    "postgres": "postgresql",
    "openbao-server": "openbao",
}

RUNTIME_LOCK_IMAGE_MAP = {
    "daprd": "daprd",
    "dapr-operator": "operator",
    "dapr-injector": "injector",
    "dapr-sentry": "sentry",
    "dapr-placement": "placement",
    "dapr-scheduler": "scheduler",
    "kafka": "kafka",
    "rabbitmq": "rabbitmq",
}

DOC_SCAN_TARGETS = (
    "deploy/README.md",
    "docs/operations/immutable-production-images.md",
    "docs/guides/deployment-docker-compose.md",
    "docs/guides/deployment-kubernetes.md",
    "docs/guides/deployment-azure-container-apps.md",
    "docs/guides/deployment-progression.md",
    "docs/guides/upgrade-path.md",
    "docs/guides/troubleshooting.md",
    "docs/getting-started/prerequisites.md",
    "docs/getting-started/quickstart.md",
    "docs/getting-started/first-domain-service.md",
    "docs/brownfield/deployment-guide.md",
    "samples/deploy/azure/main.parameters.bicepparam",
    "samples/deploy/azure/README.md",
    "samples/deploy/kubernetes/README.md",
    "samples/deploy/kubernetes/dapr-annotations-example.yaml",
)

DOC_REQUIRED_MENTIONS = {
    "deploy/README.md": ("ReleaseIdentity", "@sha256:", "immutable"),
    "docs/operations/immutable-production-images.md": ("ReleaseIdentity", "@sha256:", "rollback", "v3.94.1"),
    "docs/guides/deployment-docker-compose.md": ("ReleaseIdentity", "@sha256:", "staging"),
    "docs/guides/deployment-kubernetes.md": ("ReleaseIdentity", "@sha256:", "staging"),
    "docs/guides/deployment-azure-container-apps.md": ("ReleaseIdentity", "@sha256:", "staging"),
    "docs/guides/upgrade-path.md": ("ReleaseIdentity", "@sha256:", "rollback"),
}


def _build_unique_loader(yaml_mod):
    class UniqueLoader(yaml_mod.SafeLoader):
        """YAML loader that rejects duplicate mapping keys."""

        def construct_mapping(self, node, deep=False):
            result = super().construct_mapping(node, deep)
            if len(result) != len(node.value):
                raise ValueError("duplicate YAML key")
            return result

    return UniqueLoader


@dataclass(frozen=True)
class ImagePolicyError(Exception):
    """Support-safe validation failure naming the affected resource and evidence category."""

    resource: str
    category: str
    message: str

    def __str__(self) -> str:
        safe_message = sanitize_diagnostic(self.message)
        return f"[{self.category}] resource={self.resource}: {safe_message}"

    def to_dict(self) -> dict[str, str]:
        return {
            "resource": self.resource,
            "evidenceCategory": self.category,
            "message": sanitize_diagnostic(self.message),
        }


def sanitize_diagnostic(text: str) -> str:
    """Strip any accidental credential-shaped token from diagnostic messages."""
    redacted = SECRET_REDACTION_RE.sub("<redacted>", str(text))
    return " ".join(redacted.splitlines()).strip()[:400]


def require(condition: bool, resource: str, category: str, message: str) -> None:
    if not condition:
        raise ImagePolicyError(resource, category, message)


def is_plain_int(value: object) -> bool:
    return type(value) is int


def is_nonempty_str(value: object) -> bool:
    return isinstance(value, str) and bool(value.strip()) and value == value.strip()


def canonical_json_bytes(value: object) -> bytes:
    return json.dumps(
        value,
        sort_keys=True,
        separators=(",", ":"),
        ensure_ascii=True,
        allow_nan=False,
    ).encode("ascii")


def sha256_hex(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_digest(data: bytes) -> str:
    return "sha256:" + sha256_hex(data)


def parse_rfc3339_utc(value: object, resource: str, category: str, field: str) -> dt.datetime:
    require(
        isinstance(value, str) and RFC3339_UTC_SECOND_RE.fullmatch(value) is not None,
        resource,
        category,
        f"{field} must be an exact UTC RFC 3339 second.",
    )
    try:
        return dt.datetime.strptime(value, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=dt.timezone.utc)
    except ValueError as error:
        raise ImagePolicyError(resource, category, f"{field} is not a valid calendar UTC timestamp.") from error


def parse_strict_json_bytes(raw: bytes, resource: str, category: str) -> object:
    require(0 < len(raw) <= MAX_JSON_BYTES, resource, category, "JSON document size is out of bounds.")

    def unique_pairs(pairs: list[tuple[str, object]]) -> dict[str, object]:
        result: dict[str, object] = {}
        for key, val in pairs:
            require(key not in result, resource, category, f"Duplicate JSON key '{key}'.")
            result[key] = val
        return result

    def reject_constant(_token: str) -> object:
        raise ImagePolicyError(resource, category, "Non-finite JSON numeric constant is forbidden.")

    try:
        parsed = json.loads(raw.decode("utf-8"), object_pairs_hook=unique_pairs, parse_constant=reject_constant)
    except ImagePolicyError:
        raise
    except (UnicodeError, ValueError, RecursionError) as error:
        raise ImagePolicyError(resource, category, "Invalid UTF-8 JSON document.") from error

    def check_depth(node: object, depth: int = 0) -> None:
        require(depth <= MAX_JSON_DEPTH, resource, category, "JSON nesting exceeds maximum depth.")
        if isinstance(node, dict):
            for item in node.values():
                check_depth(item, depth + 1)
        elif isinstance(node, list):
            for item in node:
                check_depth(item, depth + 1)

    check_depth(parsed)
    return parsed


def read_safe_regular_file(base_dir: Path, rel_path: str, resource: str, category: str) -> bytes:
    """Read a regular file strictly inside base_dir without following symlinks or traversal."""
    require(
        isinstance(rel_path, str)
        and SAFE_REL_PATH_RE.fullmatch(rel_path) is not None
        and not rel_path.startswith("/")
        and all(part not in ("", ".", "..") for part in rel_path.split("/")),
        resource,
        category,
        "Unsafe relative evidence path.",
    )
    resolved_base = base_dir.resolve()
    candidate = resolved_base
    for part in rel_path.split("/"):
        candidate = candidate / part
        require(not candidate.is_symlink(), resource, category, f"Symlink path is forbidden: {rel_path}.")
    try:
        st = candidate.lstat()
    except OSError as error:
        raise ImagePolicyError(resource, category, f"Required evidence file is missing: {rel_path}.") from error
    require(stat.S_ISREG(st.st_mode), resource, category, f"Evidence path is not a regular file: {rel_path}.")
    try:
        with candidate.open("rb") as handle:
            fst = handle.fileno()
            require(stat.S_ISREG(stat.S_IFMT(os_fstat_mode(fst))), resource, category, f"Evidence handle is not regular: {rel_path}.")
            content = handle.read(MAX_JSON_BYTES + 1)
    except OSError as error:
        raise ImagePolicyError(resource, category, f"Unable to read evidence file: {rel_path}.") from error
    require(len(content) <= MAX_JSON_BYTES, resource, category, f"Evidence file exceeds byte limit: {rel_path}.")
    return content


def os_fstat_mode(fd: int) -> int:
    import os

    return os.fstat(fd).st_mode


def load_yaml_docs(text: str, resource: str, category: str) -> list[object]:
    yaml_mod = _import_yaml()
    loader = _build_unique_loader(yaml_mod)
    try:
        return list(yaml_mod.load_all(text, Loader=loader))
    except (ValueError, yaml_mod.YAMLError) as error:
        raise ImagePolicyError(resource, category, f"Invalid or duplicate-key YAML document: {error}.") from error


def load_matrix(matrix_path: Path) -> dict:
    try:
        raw = matrix_path.read_text(encoding="utf-8")
    except OSError as error:
        raise ImagePolicyError("image-matrix", "matrix-missing", f"Unable to read image matrix at {matrix_path}.") from error
    docs = load_yaml_docs(raw, "image-matrix", "matrix-schema")
    require(len(docs) == 1 and isinstance(docs[0], dict), "image-matrix", "matrix-schema", "Image matrix must be a single YAML mapping.")
    matrix = docs[0]
    require(
        set(matrix.keys()) == {"schemaVersion", "schema", "policy", "workloads"},
        "image-matrix",
        "matrix-schema",
        "Image matrix top-level keys must match closed schema.",
    )
    require(matrix["schemaVersion"] == 1, "image-matrix", "matrix-schema", "Unsupported matrix schemaVersion.")
    require(
        matrix["schema"] == "hexalith.eventstore.immutable-image-matrix.v1",
        "image-matrix",
        "matrix-schema",
        "Unexpected matrix schema identifier.",
    )
    policy = matrix["policy"]
    require(isinstance(policy, dict) and set(policy.keys()) == POLICY_KEYS, "image-matrix", "matrix-schema", "Policy keys must match closed schema.")
    require(
        isinstance(policy["approvedRegistries"], list)
        and bool(policy["approvedRegistries"])
        and all(isinstance(reg, str) and REGISTRY_SEGMENT_RE.fullmatch(reg) for reg in policy["approvedRegistries"]),
        "image-matrix",
        "matrix-schema",
        "policy.approvedRegistries must contain valid registry hostnames.",
    )
    require(
        policy["requiredEventStorePlatforms"] == ["linux/amd64", "linux/arm64"],
        "image-matrix",
        "matrix-schema",
        "policy.requiredEventStorePlatforms must be ['linux/amd64', 'linux/arm64'].",
    )
    require(
        "3.94.1" in policy["rejectedEventStoreReleases"] and "3.75.0" in policy["rejectedEventStoreReleases"],
        "image-matrix",
        "matrix-schema",
        "policy.rejectedEventStoreReleases must retain permanently rejected 3.75.0 and 3.94.1.",
    )
    require(
        tuple(policy["lifecycleStates"]) == LIFECYCLE_STATES,
        "image-matrix",
        "matrix-schema",
        "policy.lifecycleStates must enumerate prepared, externally_authorized, deployed, verified.",
    )
    require(
        is_nonempty_str(policy["expectedReleaseCodec"]),
        "image-matrix",
        "matrix-schema",
        "policy.expectedReleaseCodec must be non-empty.",
    )
    workloads = matrix["workloads"]
    require(isinstance(workloads, list) and bool(workloads), "image-matrix", "matrix-schema", "workloads must be a non-empty list.")
    seen_ids: set[str] = set()
    approved_registries = set(policy["approvedRegistries"])
    for entry in workloads:
        require(isinstance(entry, dict) and set(entry.keys()) == WORKLOAD_KEYS, "image-matrix", "matrix-schema", "Workload entry keys must match closed schema.")
        wid = entry["id"]
        require(is_nonempty_str(wid) and wid not in seen_ids, str(wid), "matrix-schema", "Workload id must be unique and non-empty.")
        seen_ids.add(wid)
        require(entry["category"] in ALLOWED_CATEGORIES, wid, "matrix-schema", "Unsupported workload category.")
        require(entry["productionPosture"] in ALLOWED_POSTURES, wid, "matrix-schema", "Unsupported productionPosture.")
        for text_field in ("owningReleaseSource", "provenanceAuthority", "allowedStagingIdentity", "updateOwner", "verificationSource"):
            require(is_nonempty_str(entry[text_field]), wid, "matrix-schema", f"{text_field} must be non-empty.")
        require(
            isinstance(entry["platformRequirements"], list)
            and all(is_nonempty_str(p) for p in entry["platformRequirements"]),
            wid,
            "matrix-schema",
            "platformRequirements must be a list of non-empty strings.",
        )
        require(
            isinstance(entry["appHostScope"], list) and bool(entry["appHostScope"]),
            wid,
            "matrix-schema",
            "appHostScope must be a non-empty list.",
        )
        posture = entry["productionPosture"]
        if posture == "release-identity-digest-required":
            require(entry["requiredProductionDigest"] == "from-validated-release-identity", wid, "matrix-schema", "Released EventStore workload must resolve digest from validated ReleaseIdentity.")
            require(entry["hexalithPublishContainer"] is True, wid, "release-ownership", "Released EventStore workload must opt into HexalithPublishContainer.")
            require(is_nonempty_str(entry["ad22IdentityMapping"]) and entry["ad22IdentityMapping"] == entry["repository"], wid, "release-ownership", "Released EventStore workload must declare matching AD-22 identity mapping.")
            require(entry["platformRequirements"] == ["linux/amd64", "linux/arm64"], wid, "matrix-schema", "Released EventStore workload must require linux/amd64 and linux/arm64.")
            _validate_repository_approved(entry["repository"], approved_registries, wid)
        elif posture == "pinned-third-party-digest-required":
            _validate_repository_approved(entry["repository"], approved_registries, wid)
            repo, digest = parse_production_image_reference(
                entry["requiredProductionDigest"],
                resource=wid,
                approved_registries=approved_registries,
                expected_repository=entry["repository"],
                rejected_releases=set(policy["rejectedEventStoreReleases"]),
            )
            require(repo == entry["repository"] and SHA256_DIGEST_RE.fullmatch(digest) is not None, wid, "third-party-pin", "Third-party workload must pin exact repository@sha256 digest.")
            require(bool(entry["platformRequirements"]), wid, "third-party-pin", "Third-party workload must declare platformRequirements.")
            if entry["pinnedChildren"] is not None:
                require(isinstance(entry["pinnedChildren"], dict) and bool(entry["pinnedChildren"]), wid, "third-party-pin", "pinnedChildren must be a mapping when present.")
                for plat, child_digest in entry["pinnedChildren"].items():
                    require(plat in entry["platformRequirements"], wid, "third-party-pin", f"Unexpected pinnedChildren platform '{plat}'.")
                    require(isinstance(child_digest, str) and SHA256_DIGEST_RE.fullmatch(child_digest) is not None, wid, "third-party-pin", f"Invalid child digest for platform '{plat}'.")
        elif posture == "externalized-platform-contract":
            require(entry["requiredProductionDigest"] == "externalized-platform-owned-contract", wid, "matrix-schema", "Externalized workload must mark requiredProductionDigest as externalized-platform-owned-contract.")
            require(is_nonempty_str(entry["externalizationContract"]), wid, "matrix-schema", "Externalized workload must document externalizationContract.")
        elif posture == "blocked-unreleased":
            require(entry["requiredProductionDigest"] == "unreleased-blocked", wid, "release-ownership", "Blocked unreleased workload must declare requiredProductionDigest=unreleased-blocked.")
            require(entry["hexalithPublishContainer"] is False, wid, "release-ownership", "Blocked unreleased workload must have hexalithPublishContainer=false.")
            require(entry["ad22IdentityMapping"] is None, wid, "release-ownership", "Blocked unreleased workload must not declare ad22IdentityMapping.")
        elif posture == "excluded-non-production":
            require(entry["requiredProductionDigest"] == "excluded-non-production", wid, "matrix-schema", "Excluded non-production workload must declare requiredProductionDigest=excluded-non-production.")
    return matrix


def _validate_repository_approved(repository: object, approved_registries: set[str], resource: str) -> None:
    require(is_nonempty_str(repository), resource, "repository-not-approved", "Repository must be non-empty.")
    parts = str(repository).split("/")
    require(len(parts) >= 2 and REGISTRY_SEGMENT_RE.fullmatch(parts[0]) is not None, resource, "local-or-unqualified-image", "Repository must include an explicit registry hostname and path.")
    require(all(REPO_SEGMENT_RE.fullmatch(segment) is not None for segment in parts[1:]), resource, "repository-not-approved", "Repository path contains invalid characters.")
    require(parts[0] in approved_registries, resource, "repository-not-approved", f"Registry '{parts[0]}' is not in approvedRegistries.")


def _parse_csproj_container_props(csproj_path: Path) -> tuple[bool, bool, str]:
    tree = ET.parse(csproj_path)
    root = tree.getroot()
    enable = False
    publish = False
    repo = ""
    for pg in root.findall("PropertyGroup"):
        for child in pg:
            tag = child.tag.split("}")[-1]
            text = (child.text or "").strip()
            if tag == "EnableContainer" and text.lower() == "true":
                enable = True
            elif tag == "HexalithPublishContainer" and text.lower() == "true":
                publish = True
            elif tag == "ContainerRepository" and text:
                repo = text
    return enable, publish, repo


def validate_matrix_against_repo(matrix_path: Path, repo_root: Path) -> dict:
    """Validate matrix schema AND cross-check live repository projects, runtime lock, and pinned fixtures."""
    matrix = load_matrix(matrix_path)
    workloads = {item["id"]: item for item in matrix["workloads"]}
    policy = matrix["policy"]

    # 1. Cross-check every <EnableContainer>true</EnableContainer> .csproj under src/ and samples/.
    discovered_projects: dict[str, tuple[bool, str]] = {}
    for parent in ("src", "samples"):
        base = repo_root / parent
        if not base.is_dir():
            continue
        for csproj in sorted(base.rglob("*.csproj")):
            rel = csproj.relative_to(repo_root).as_posix()
            enable, publish, repo_name = _parse_csproj_container_props(csproj)
            if enable:
                discovered_projects[rel] = (publish, repo_name)

    matrix_projects = {
        item["projectPath"]: item
        for item in matrix["workloads"]
        if item["projectPath"] is not None
    }
    require(
        set(discovered_projects.keys()) == set(matrix_projects.keys()),
        "image-matrix",
        "release-ownership",
        f"Container-enabled projects mismatch matrix: discovered={sorted(discovered_projects)} matrix={sorted(matrix_projects)}.",
    )
    for rel_path, (publish_flag, repo_name) in discovered_projects.items():
        entry = matrix_projects[rel_path]
        wid = entry["id"]
        expected_repo = f"registry.hexalith.com/{repo_name}"
        require(entry["repository"] == expected_repo, wid, "release-ownership", f"Matrix repository must match ContainerRepository '{expected_repo}'.")
        require(entry["hexalithPublishContainer"] is publish_flag, wid, "release-ownership", f"Matrix hexalithPublishContainer must match project property ({publish_flag}).")
        if publish_flag:
            require(entry["productionPosture"] == "release-identity-digest-required", wid, "release-ownership", "Published container project must require validated ReleaseIdentity digest.")
        else:
            require(entry["productionPosture"] in ("blocked-unreleased", "excluded-non-production"), wid, "release-ownership", "Non-published project with ContainerRepository cannot be treated as a released production artifact.")

    # 2. Verify release-packages.json exists and has 14 unique Hexalith.EventStore.* entries.
    packages_path = repo_root / policy["releasePackagesManifest"]
    require(packages_path.is_file(), "release-packages", "release-manifest-missing", "tools/release-packages.json is missing.")
    pkg_doc = parse_strict_json_bytes(packages_path.read_bytes(), "release-packages", "release-manifest-invalid")
    require(isinstance(pkg_doc, dict) and isinstance(pkg_doc.get("packages"), list), "release-packages", "release-manifest-invalid", "Invalid release-packages.json structure.")
    pkg_ids = [item.get("id") for item in pkg_doc["packages"] if isinstance(item, dict)]
    require(len(pkg_ids) == 14 and len(set(pkg_ids)) == 14, "release-packages", "release-manifest-invalid", "Release package inventory must contain exactly 14 unique packages.")

    # 3. Cross-check DAPR + Kafka + RabbitMQ digests against runtime-lock-1.19.3.json.
    lock_path = repo_root / policy["runtimeLockSource"]
    require(lock_path.is_file(), "runtime-lock", "third-party-pin", "Runtime lock file is missing.")
    lock_doc = parse_strict_json_bytes(lock_path.read_bytes(), "runtime-lock", "third-party-pin")
    require(isinstance(lock_doc, dict) and isinstance(lock_doc.get("images"), dict), "runtime-lock", "third-party-pin", "Invalid runtime lock schema.")
    for wid, lock_key in RUNTIME_LOCK_IMAGE_MAP.items():
        require(wid in workloads, wid, "matrix-schema", f"Matrix missing runtime-lock workload '{wid}'.")
        entry = workloads[wid]
        lock_img = lock_doc["images"][lock_key]
        if entry["productionPosture"] == "pinned-third-party-digest-required":
            require(entry["requiredProductionDigest"] == lock_img["reference"], wid, "third-party-pin", f"Matrix digest does not match runtime-lock '{lock_key}'.")
        else:
            # Deferred templates (e.g. RabbitMQ under AD-26 Kafka-only MVP) keep their reviewed lock reference in allowedStagingIdentity.
            require(lock_img["reference"] in entry["allowedStagingIdentity"], wid, "third-party-pin", f"Deferred matrix workload '{wid}' must retain runtime-lock reference in allowedStagingIdentity.")
        expected_children = {
            "linux/amd64": lock_img["children"]["amd64"]["digest"],
            "linux/arm64": lock_img["children"]["arm64"]["digest"],
        }
        require(entry["pinnedChildren"] == expected_children, wid, "third-party-pin", f"Matrix pinnedChildren do not match runtime-lock '{lock_key}'.")

    # 4. Cross-check OpenBao against HexalithEventStoreOpenBaoOptions.cs and openbao-secret-contract.yaml.
    require("openbao" in workloads, "openbao", "matrix-schema", "Matrix missing openbao entry.")
    openbao_opts = (repo_root / "src/Hexalith.EventStore.Aspire/HexalithEventStoreOpenBaoOptions.cs").read_text(encoding="utf-8")
    m_sha = re.search(r'DefaultImageSha256\s*=\s*"([0-9a-f]{64})"', openbao_opts)
    require(m_sha is not None, "openbao", "third-party-pin", "Unable to locate DefaultImageSha256 in HexalithEventStoreOpenBaoOptions.cs.")
    expected_openbao = f"quay.io/openbao/openbao@sha256:{m_sha.group(1)}"
    require(workloads["openbao"]["requiredProductionDigest"] == expected_openbao, "openbao", "third-party-pin", "Matrix OpenBao digest must match HexalithEventStoreOpenBaoOptions.")
    openbao_contract_path = repo_root / "deploy/dapr/openbao-secret-contract.yaml"
    require(openbao_contract_path.is_file(), "openbao", "third-party-pin", "deploy/dapr/openbao-secret-contract.yaml is missing.")
    openbao_contract = load_yaml_docs(openbao_contract_path.read_text(encoding="utf-8"), "openbao", "third-party-pin")[0]
    pinned_local_dev = openbao_contract["openBaoSecurityFloor"]["pinnedLocalDevImage"]
    require(
        isinstance(pinned_local_dev, str) and pinned_local_dev.endswith(f"@sha256:{m_sha.group(1)}"),
        "openbao",
        "third-party-pin",
        "Matrix OpenBao digest must match deploy/dapr/openbao-secret-contract.yaml pinnedLocalDevImage.",
    )
    old_phase_a_openbao = lock_doc["openbao"]["reference"]
    require(workloads["openbao"]["requiredProductionDigest"] != old_phase_a_openbao, "openbao", "third-party-pin", "Production OpenBao digest must not reuse Phase A 2.6.2 digest below AD-24 floor.")

    # 5. Cross-check PostgreSQL and Redis against Oq8PostgresqlFixture.cs and scripts/ci-product-checks.py.
    require("postgresql" in workloads and "redis" in workloads, "image-matrix", "matrix-schema", "Matrix must include postgresql and redis.")
    oq8_src = (repo_root / "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/Oq8PostgresqlFixture.cs").read_text(encoding="utf-8")
    m_pg = re.search(r'PostgresImage\s*=\s*"postgres@(sha256:[0-9a-f]{64})"', oq8_src)
    require(m_pg is not None, "postgresql", "third-party-pin", "Unable to locate PostgresImage digest in Oq8PostgresqlFixture.cs.")
    require(workloads["postgresql"]["requiredProductionDigest"] == f"docker.io/library/postgres@{m_pg.group(1)}", "postgresql", "third-party-pin", "Matrix PostgreSQL digest must match Oq8PostgresqlFixture.")

    ci_checks_src = (repo_root / "scripts/ci-product-checks.py").read_text(encoding="utf-8")
    m_redis = re.search(r'REDIS\s*=\s*"redis@(sha256:[0-9a-f]{64})"', ci_checks_src)
    require(m_redis is not None, "redis", "third-party-pin", "Unable to locate REDIS digest in scripts/ci-product-checks.py.")
    require(workloads["redis"]["productionPosture"] == "excluded-non-production", "redis", "matrix-schema", "AD-26 requires Redis to be excluded from production profiles.")
    require(f"docker.io/library/redis@{m_redis.group(1)}" in workloads["redis"]["allowedStagingIdentity"], "redis", "third-party-pin", "Matrix Redis dev/test pin must match scripts/ci-product-checks.py.")

    # 6. Ensure required AppHost / externalized / dev-only coverage is complete.
    required_ids = {
        "eventstore", "eventstore-admin", "eventstore-admin-ui", "eventstore-operations",
        "sample", "sample-api", "sample-blazor-ui", "tenants", "tenants-api",
        "eventstore-test-subscriber", "docker-dashboard", "k8s-dashboard", "keycloak",
        "daprd", "dapr-operator", "dapr-injector", "dapr-sentry", "dapr-placement", "dapr-scheduler",
        "openbao", "postgresql", "kafka", "redis", "rabbitmq", "cosmosdb", "servicebus", "external-oidc",
    }
    missing_ids = sorted(required_ids - set(workloads.keys()))
    require(not missing_ids, "image-matrix", "matrix-incomplete", f"Matrix missing required workloads: {missing_ids}.")

    return {
        "status": "valid",
        "schema": matrix["schema"],
        "workloadCount": len(workloads),
        "releasedEventStoreWorkloads": sorted(
            wid for wid, w in workloads.items() if w["productionPosture"] == "release-identity-digest-required"
        ),
        "blockedUnreleasedWorkloads": sorted(
            wid for wid, w in workloads.items() if w["productionPosture"] == "blocked-unreleased"
        ),
        "pinnedThirdPartyWorkloads": sorted(
            wid for wid, w in workloads.items() if w["productionPosture"] == "pinned-third-party-digest-required"
        ),
        "externalizedWorkloads": sorted(
            wid for wid, w in workloads.items() if w["productionPosture"] == "externalized-platform-contract"
        ),
        "excludedNonProductionWorkloads": sorted(
            wid for wid, w in workloads.items() if w["productionPosture"] == "excluded-non-production"
        ),
        "externalAuthorityStatus": policy["externalAuthorityStatus"],
        "productionAuthorityGranted": False,
    }


def parse_production_image_reference(
    raw_ref: object,
    *,
    resource: str,
    approved_registries: set[str],
    expected_repository: str | None = None,
    rejected_releases: set[str] | None = None,
) -> tuple[str, str]:
    """Parse and strictly validate a production image reference as repository@sha256:<64 hex>."""
    if raw_ref is None or not isinstance(raw_ref, str) or not raw_ref.strip():
        raise ImagePolicyError(resource, "variable-missing", "Production image reference is missing or empty.")
    if UNRESOLVED_VAR_RE.search(raw_ref):
        raise ImagePolicyError(resource, "variable-unresolved", "Production image reference contains an unresolved variable or placeholder.")
    if raw_ref != raw_ref.strip() or any(ch in raw_ref for ch in ("\r", "\n", "\t", " ")):
        raise ImagePolicyError(resource, "digest-malformed", "Production image reference must not contain whitespace or control characters.")
    for rejected in (rejected_releases or set()):
        if re.search(rf"(^|[:/@v_-]){re.escape(rejected)}($|[^0-9a-zA-Z])", raw_ref):
            raise ImagePolicyError(resource, "rejected-release", f"Image reference cites permanently rejected release {rejected}.")

    if "@" not in raw_ref:
        # Distinguish tag-only / mutable / branch / channel / SemVer / local image.
        raise ImagePolicyError(
            resource,
            "mutable-or-tag-reference",
            "Production image must use an immutable repository@sha256:<64 lowercase hex> digest, not a tag or local name.",
        )

    repo_part, digest_part = raw_ref.split("@", 1)
    if "@" in digest_part:
        raise ImagePolicyError(resource, "digest-malformed", "Image reference contains multiple '@' separators.")

    # Reject tag+digest (e.g., repo:1.2.3@sha256:... or repo:latest@sha256:...).
    # A colon is only permitted as an optional port in the registry segment before the first '/'.
    first_slash = repo_part.find("/")
    if first_slash < 0:
        raise ImagePolicyError(resource, "local-or-unqualified-image", "Image repository must include an approved registry hostname and path.")
    registry_part = repo_part[:first_slash]
    path_part = repo_part[first_slash + 1:]
    if ":" in path_part:
        raise ImagePolicyError(
            resource,
            "tag-qualified-digest-forbidden",
            "Production image reference must use pure repository@sha256:<digest> without a tag qualifier.",
        )
    if REGISTRY_SEGMENT_RE.fullmatch(registry_part) is None:
        raise ImagePolicyError(resource, "local-or-unqualified-image", "Image repository must start with a valid qualified registry hostname.")
    if not path_part or any(REPO_SEGMENT_RE.fullmatch(seg) is None for seg in path_part.split("/")):
        raise ImagePolicyError(resource, "repository-not-approved", "Image repository path is malformed.")
    if not SHA256_DIGEST_RE.fullmatch(digest_part):
        raise ImagePolicyError(resource, "digest-malformed", "Image digest must be sha256:<64 lowercase hex>.")

    match = STRICT_DIGEST_REF_RE.fullmatch(raw_ref)
    require(match is not None, resource, "digest-malformed", "Image reference failed strict digest grammar.")
    if registry_part not in approved_registries:
        raise ImagePolicyError(resource, "repository-not-approved", f"Registry '{registry_part}' is not in approvedRegistries.")
    if expected_repository is not None and repo_part != expected_repository:
        raise ImagePolicyError(
            resource,
            "repository-not-approved",
            f"Image repository '{repo_part}' does not match approved repository '{expected_repository}'.",
        )
    return repo_part, digest_part


def _validate_external_authorization(auth: object, resource: str, category: str) -> dict:
    require(isinstance(auth, dict), resource, category, "External authorization record must be an object.")
    require(
        set(auth.keys()) == {"id", "sha256", "issuer", "approvedAt"},
        resource,
        category,
        "External authorization record keys must match closed schema.",
    )
    require(is_nonempty_str(auth["id"]), resource, category, "External authorization id is required.")
    require(isinstance(auth["sha256"], str) and SHA256_HEX_RE.fullmatch(auth["sha256"]) is not None, resource, category, "External authorization sha256 must be 64 lowercase hex.")
    require(is_nonempty_str(auth["issuer"]), resource, category, "External authorization issuer is required.")
    parse_rfc3339_utc(auth["approvedAt"], resource, category, "approvedAt")
    return auth


def verify_provenance(
    evidence_dir: Path,
    *,
    matrix: dict,
    repo_root: Path = ROOT,
    expected_digest: str | None = None,
    expected_release_identity_sha256: str | None = None,
) -> dict:
    """Verify retained raw OCI index/child/config bytes and release lineage against one unmodified ReleaseIdentity."""
    policy = matrix["policy"]
    workloads = {item["id"]: item for item in matrix["workloads"]}
    approved_registries = set(policy["approvedRegistries"])
    rejected_releases = set(policy["rejectedEventStoreReleases"])

    raw_identity = read_safe_regular_file(evidence_dir, "release-identity.json", "release-identity", "release-identity-missing")
    identity = parse_strict_json_bytes(raw_identity, "release-identity", "release-identity-schema")
    require(isinstance(identity, dict), "release-identity", "release-identity-schema", "ReleaseIdentity must be a JSON object.")

    # Enforce unmodified canonical bytes (rejecting noncanonical reserialization).
    canonical_identity = canonical_json_bytes(identity)
    require(
        raw_identity == canonical_identity,
        "release-identity",
        "release-identity-noncanonical",
        "release-identity.json must contain exact unmodified canonical UTF-8 JSON bytes.",
    )
    identity_sha256 = sha256_hex(raw_identity)
    if expected_release_identity_sha256 is not None:
        require(
            SHA256_HEX_RE.fullmatch(expected_release_identity_sha256) is not None,
            "release-identity",
            "digest-malformed",
            "Expected ReleaseIdentity SHA-256 must be 64 lowercase hex.",
        )
        require(
            identity_sha256 == expected_release_identity_sha256,
            "release-identity",
            "release-identity-mismatch",
            "Observed ReleaseIdentity SHA-256 does not match expected ReleaseIdentity.",
        )

    expected_top_keys = {"schema", "schemaVersion", "codec", "lifecycle", "release", "workflow", "packages", "image"}
    require(set(identity.keys()) == expected_top_keys, "release-identity", "release-identity-schema", "ReleaseIdentity keys must match closed schema.")
    require(identity["schema"] == "hexalith.eventstore.release-identity.v1", "release-identity", "release-identity-schema", "Unsupported ReleaseIdentity schema.")
    require(is_plain_int(identity["schemaVersion"]) and identity["schemaVersion"] == 1, "release-identity", "release-identity-schema", "Unsupported ReleaseIdentity schemaVersion.")

    # 1. Codec authority (single expected codec; alternate codec fails closed).
    codec = identity["codec"]
    require(
        isinstance(codec, dict) and set(codec.keys()) == {"id", "schemaVersion", "verifierSha256"},
        "release-identity",
        "codec-invalid",
        "ReleaseIdentity codec block must match closed schema.",
    )
    require(codec["id"] == policy["expectedReleaseCodec"], "release-identity", "alternate-codec-forbidden", "Alternate release evidence codec is forbidden.")
    require(is_plain_int(codec["schemaVersion"]) and codec["schemaVersion"] == 1, "release-identity", "codec-invalid", "Unsupported codec schemaVersion.")
    require(isinstance(codec["verifierSha256"], str) and SHA256_HEX_RE.fullmatch(codec["verifierSha256"]) is not None, "release-identity", "codec-invalid", "Codec verifierSha256 must be 64 lowercase hex.")

    # 2. Lifecycle state honesty.
    lifecycle = identity["lifecycle"]
    require(
        isinstance(lifecycle, dict) and set(lifecycle.keys()) == {"state", "externalAuthorization"},
        "release-identity",
        "lifecycle-invalid",
        "ReleaseIdentity lifecycle block must match closed schema.",
    )
    lifecycle_state = lifecycle["state"]
    require(lifecycle_state in LIFECYCLE_STATES, "release-identity", "lifecycle-invalid", "Unsupported lifecycle state.")
    ext_auth = lifecycle["externalAuthorization"]
    if lifecycle_state == "prepared":
        require(ext_auth is None, "release-identity", "lifecycle-invalid", "Prepared state must not carry externalAuthorization.")
    else:
        _validate_external_authorization(ext_auth, "release-identity", "authority-missing")

    # 3. Release metadata and rejected-release gate.
    rel = identity["release"]
    require(
        isinstance(rel, dict) and set(rel.keys()) == {"repository", "version", "tag", "sourceSha", "status", "rejected"},
        "release-identity",
        "release-identity-schema",
        "ReleaseIdentity release block must match closed schema.",
    )
    require(rel["repository"] == CANONICAL_REPO_SLUG, "release-identity", "mixed-lineage", "Release repository must be Hexalith/Hexalith.EventStore.")
    version = rel["version"]
    require(isinstance(version, str) and SEMVER_RE.fullmatch(version) is not None, "release-identity", "release-identity-schema", "Release version must be valid SemVer.")
    require(version not in rejected_releases, "release-identity", "rejected-release", f"Release {version} is permanently rejected and non-authorizing.")
    require(rel["rejected"] is False and rel["status"] == "passed", "release-identity", "rejected-release", "Failed or rejected release cannot be promoted.")
    require(rel["tag"] == f"v{version}", "release-identity", "mixed-lineage", "Release tag must equal v<version>.")
    source_sha = rel["sourceSha"]
    require(isinstance(source_sha, str) and GIT_SHA_RE.fullmatch(source_sha) is not None, "release-identity", "release-identity-schema", "Release sourceSha must be lowercase 40-hex commit SHA.")

    # 4. Workflow / Builds authority.
    wf = identity["workflow"]
    require(
        isinstance(wf, dict)
        and set(wf.keys()) == {"repository", "workflowPath", "workflowRevision", "runId", "runAttempt", "buildsCommitSha", "authorityStatus"},
        "release-identity",
        "workflow-authority-invalid",
        "ReleaseIdentity workflow block must match closed schema.",
    )
    require(wf["repository"] == CANONICAL_REPO_SLUG, "release-identity", "mixed-lineage", "Workflow repository must match Hexalith/Hexalith.EventStore.")
    require(wf["workflowPath"] == ".github/workflows/release.yml", "release-identity", "workflow-authority-invalid", "Workflow path must be .github/workflows/release.yml.")
    require(isinstance(wf["workflowRevision"], str) and GIT_SHA_RE.fullmatch(wf["workflowRevision"]) is not None, "release-identity", "workflow-authority-invalid", "workflowRevision must be lowercase 40-hex SHA.")
    require(isinstance(wf["buildsCommitSha"], str) and GIT_SHA_RE.fullmatch(wf["buildsCommitSha"]) is not None, "release-identity", "workflow-authority-invalid", "buildsCommitSha must be lowercase 40-hex SHA.")
    require(is_plain_int(wf["runId"]) and wf["runId"] > 0, "release-identity", "workflow-authority-invalid", "workflow.runId must be a positive integer.")
    require(is_plain_int(wf["runAttempt"]) and wf["runAttempt"] > 0, "release-identity", "workflow-authority-invalid", "workflow.runAttempt must be a positive integer.")
    require(wf["authorityStatus"] in ("verified", "prepared-local"), "release-identity", "workflow-authority-invalid", "Workflow authority status must be verified or prepared-local.")
    if lifecycle_state != "prepared":
        require(wf["authorityStatus"] == "verified", "release-identity", "workflow-authority-invalid", "Externally authorized/deployed/verified lineage requires verified workflow authority.")

    # 5. Package / release manifest consistency (14 exact EventStore packages).
    pkgs = identity["packages"]
    require(
        isinstance(pkgs, dict) and set(pkgs.keys()) == {"manifestPath", "manifestSha256", "items"},
        "release-identity",
        "package-manifest-invalid",
        "ReleaseIdentity packages block must match closed schema.",
    )
    require(pkgs["manifestPath"] == policy["releasePackagesManifest"], "release-identity", "package-manifest-invalid", "packages.manifestPath must reference tools/release-packages.json.")
    require(isinstance(pkgs["manifestSha256"], str) and SHA256_HEX_RE.fullmatch(pkgs["manifestSha256"]) is not None, "release-identity", "package-manifest-invalid", "packages.manifestSha256 must be 64 lowercase hex.")
    repo_manifest_path = repo_root / policy["releasePackagesManifest"]
    require(repo_manifest_path.is_file(), "release-identity", "package-manifest-invalid", "tools/release-packages.json not found in repository.")
    repo_manifest_doc = parse_strict_json_bytes(repo_manifest_path.read_bytes(), "release-packages", "package-manifest-invalid")
    expected_pkg_ids = sorted(item["id"] for item in repo_manifest_doc["packages"])
    items = pkgs["items"]
    require(isinstance(items, list) and len(items) == len(expected_pkg_ids), "release-identity", "package-manifest-invalid", "Release package list must match the exact 14-package release manifest.")
    observed_pkg_ids: list[str] = []
    for pkg_item in items:
        require(
            isinstance(pkg_item, dict) and set(pkg_item.keys()) == {"id", "version", "sha256"},
            "release-identity",
            "package-manifest-invalid",
            "Package item keys must match closed schema.",
        )
        require(pkg_item["version"] == version, "release-identity", "mixed-lineage", f"Package {pkg_item['id']} version does not match release version.")
        require(isinstance(pkg_item["sha256"], str) and SHA256_HEX_RE.fullmatch(pkg_item["sha256"]) is not None, "release-identity", "package-manifest-invalid", f"Package {pkg_item['id']} sha256 is malformed.")
        observed_pkg_ids.append(pkg_item["id"])
    require(sorted(observed_pkg_ids) == expected_pkg_ids, "release-identity", "package-manifest-invalid", "Package IDs do not match the canonical 14-package manifest.")

    # 6. Image ownership and AD-22 mapping gate (AC4).
    img = identity["image"]
    require(
        isinstance(img, dict) and set(img.keys()) == {"workloadId", "repository", "resolvedFromTag", "index", "children"},
        "release-identity",
        "release-identity-schema",
        "ReleaseIdentity image block must match closed schema.",
    )
    workload_id = img["workloadId"]
    require(isinstance(workload_id, str) and workload_id in workloads, str(workload_id), "release-ownership", "Workload is not registered in the canonical image matrix.")
    matrix_entry = workloads[workload_id]
    require(
        matrix_entry["productionPosture"] == "release-identity-digest-required"
        and matrix_entry["hexalithPublishContainer"] is True
        and matrix_entry["ad22IdentityMapping"] == matrix_entry["repository"],
        workload_id,
        "release-ownership",
        f"Workload '{workload_id}' is not an externally released EventStore artifact with AD-22 identity mapping.",
    )
    require(img["repository"] == matrix_entry["repository"], workload_id, "repository-not-approved", "ReleaseIdentity image repository does not match canonical matrix repository.")
    _validate_repository_approved(img["repository"], approved_registries, workload_id)
    require(img["resolvedFromTag"] is False, workload_id, "tag-reresolution-forbidden", "ReleaseIdentity image digest must come from retained release evidence, never tag re-resolution.")

    # 7. Raw OCI index, child manifests, image configs, provenance labels, and child health smokes.
    idx_meta = img["index"]
    require(
        isinstance(idx_meta, dict) and set(idx_meta.keys()) == {"digest", "size", "mediaType", "rawPath"},
        workload_id,
        "oci-index-invalid",
        "ReleaseIdentity image.index must match closed schema.",
    )
    require(isinstance(idx_meta["digest"], str) and SHA256_DIGEST_RE.fullmatch(idx_meta["digest"]) is not None, workload_id, "digest-malformed", "Index digest must be sha256:<64 lowercase hex>.")
    require(is_plain_int(idx_meta["size"]) and idx_meta["size"] > 0, workload_id, "oci-index-invalid", "Index size must be a positive integer.")
    require(idx_meta["mediaType"] == OCI_INDEX_MEDIA_TYPE, workload_id, "oci-index-invalid", "Index mediaType must be application/vnd.oci.image.index.v1+json.")

    raw_index_bytes = read_safe_regular_file(evidence_dir, idx_meta["rawPath"], workload_id, "oci-evidence-missing")
    require(len(raw_index_bytes) == idx_meta["size"], workload_id, "oci-index-invalid", "Raw OCI index byte size mismatch.")
    require(sha256_digest(raw_index_bytes) == idx_meta["digest"], workload_id, "oci-index-invalid", "Raw OCI index SHA-256 digest mismatch.")
    index_doc = parse_strict_json_bytes(raw_index_bytes, workload_id, "oci-index-invalid")
    require(isinstance(index_doc, dict), workload_id, "oci-index-invalid", "Raw OCI index must be a JSON object.")
    require(index_doc.get("schemaVersion") == 2 and index_doc.get("mediaType") == OCI_INDEX_MEDIA_TYPE, workload_id, "oci-index-invalid", "Raw OCI index must be schemaVersion 2 OCI image index.")
    index_manifests = index_doc.get("manifests")
    require(isinstance(index_manifests, list) and len(index_manifests) == 2, workload_id, "nonconforming-index-shape", "OCI index must contain exactly two direct platform child manifests (linux/amd64 and linux/arm64).")

    descriptors_by_platform: dict[str, dict] = {}
    for desc in index_manifests:
        require(isinstance(desc, dict), workload_id, "nonconforming-index-shape", "Index descriptor must be an object.")
        plat = desc.get("platform")
        require(isinstance(plat, dict), workload_id, "nonconforming-index-shape", "Index descriptor must declare platform metadata.")
        os_name = plat.get("os")
        arch = plat.get("architecture")
        variant = plat.get("variant")
        require(os_name == "linux" and arch in ("amd64", "arm64"), workload_id, "nonconforming-index-shape", "Index child platform must be linux/amd64 or linux/arm64.")
        require(variant is None or (arch == "arm64" and variant == "v8"), workload_id, "nonconforming-index-shape", "Unexpected platform variant in OCI index.")
        plat_key = f"{os_name}/{arch}"
        require(plat_key not in descriptors_by_platform, workload_id, "nonconforming-index-shape", f"Duplicate platform '{plat_key}' in OCI index.")
        descriptors_by_platform[plat_key] = desc

    required_platforms = tuple(policy["requiredEventStorePlatforms"])
    require(set(descriptors_by_platform.keys()) == set(required_platforms), workload_id, "nonconforming-index-shape", "OCI index platforms must be exact linux/amd64 and linux/arm64.")

    children_meta = img["children"]
    require(isinstance(children_meta, dict) and set(children_meta.keys()) == set(required_platforms), workload_id, "oci-child-invalid", "ReleaseIdentity image.children must contain exact linux/amd64 and linux/arm64 entries.")

    child_manifest_digests: dict[str, str] = {}
    child_config_digests: dict[str, str] = {}
    observed_created_values: set[str] = set()
    expected_release_urls = {
        f"{CANONICAL_REPO_URL}/releases/tag/v{version}",
        f"{CANONICAL_REPO_URL}/commit/{source_sha}",
    }
    expected_doc_url = f"{CANONICAL_REPO_URL}/blob/{source_sha}/README.md"

    for plat_key in required_platforms:
        desc = descriptors_by_platform[plat_key]
        child = children_meta[plat_key]
        require(isinstance(child, dict) and set(child.keys()) == {"manifest", "config", "smoke"}, workload_id, "oci-child-invalid", f"Child '{plat_key}' keys must match closed schema.")
        man_meta = child["manifest"]
        cfg_meta = child["config"]
        smoke = child["smoke"]

        require(isinstance(man_meta, dict) and set(man_meta.keys()) == {"digest", "size", "mediaType", "rawPath"}, workload_id, "oci-child-invalid", f"Child '{plat_key}' manifest descriptor schema invalid.")
        require(man_meta["mediaType"] == OCI_MANIFEST_MEDIA_TYPE and desc.get("mediaType") == OCI_MANIFEST_MEDIA_TYPE, workload_id, "oci-child-invalid", f"Child '{plat_key}' manifest mediaType must be OCI image manifest.")
        require(isinstance(man_meta["digest"], str) and SHA256_DIGEST_RE.fullmatch(man_meta["digest"]) is not None, workload_id, "digest-malformed", f"Child '{plat_key}' manifest digest malformed.")
        require(is_plain_int(man_meta["size"]) and man_meta["size"] > 0, workload_id, "oci-child-invalid", f"Child '{plat_key}' manifest size invalid.")
        require(desc.get("digest") == man_meta["digest"] and desc.get("size") == man_meta["size"], workload_id, "oci-chain-mismatch", f"Index descriptor for '{plat_key}' disagrees with ReleaseIdentity child manifest.")

        raw_man_bytes = read_safe_regular_file(evidence_dir, man_meta["rawPath"], workload_id, "oci-evidence-missing")
        require(len(raw_man_bytes) == man_meta["size"] and sha256_digest(raw_man_bytes) == man_meta["digest"], workload_id, "oci-chain-mismatch", f"Raw manifest bytes for '{plat_key}' do not match recorded digest/size.")
        man_doc = parse_strict_json_bytes(raw_man_bytes, workload_id, "oci-child-invalid")
        require(isinstance(man_doc, dict) and man_doc.get("schemaVersion") == 2 and man_doc.get("mediaType") == OCI_MANIFEST_MEDIA_TYPE, workload_id, "oci-child-invalid", f"Raw manifest JSON for '{plat_key}' is invalid.")
        layers = man_doc.get("layers")
        require(isinstance(layers, list) and bool(layers), workload_id, "oci-child-invalid", f"Child '{plat_key}' manifest must list layers.")
        for layer in layers:
            require(
                isinstance(layer, dict)
                and layer.get("mediaType") in OCI_LAYER_MEDIA_TYPES
                and isinstance(layer.get("digest"), str)
                and SHA256_DIGEST_RE.fullmatch(layer["digest"]) is not None
                and is_plain_int(layer.get("size"))
                and layer["size"] > 0,
                workload_id,
                "oci-child-invalid",
                f"Child '{plat_key}' layer descriptor is invalid.",
            )

        man_cfg_desc = man_doc.get("config")
        require(isinstance(cfg_meta, dict) and set(cfg_meta.keys()) == {"digest", "size", "mediaType", "rawPath"}, workload_id, "oci-config-invalid", f"Child '{plat_key}' config metadata schema invalid.")
        require(isinstance(man_cfg_desc, dict) and man_cfg_desc.get("mediaType") == OCI_CONFIG_MEDIA_TYPE and cfg_meta["mediaType"] == OCI_CONFIG_MEDIA_TYPE, workload_id, "oci-config-invalid", f"Child '{plat_key}' config mediaType must be OCI image config.")
        require(isinstance(cfg_meta["digest"], str) and SHA256_DIGEST_RE.fullmatch(cfg_meta["digest"]) is not None, workload_id, "digest-malformed", f"Child '{plat_key}' config digest malformed.")
        require(is_plain_int(cfg_meta["size"]) and cfg_meta["size"] > 0, workload_id, "oci-config-invalid", f"Child '{plat_key}' config size invalid.")
        require(man_cfg_desc.get("digest") == cfg_meta["digest"] and man_cfg_desc.get("size") == cfg_meta["size"], workload_id, "oci-chain-mismatch", f"Manifest config descriptor for '{plat_key}' disagrees with ReleaseIdentity.")

        raw_cfg_bytes = read_safe_regular_file(evidence_dir, cfg_meta["rawPath"], workload_id, "oci-evidence-missing")
        require(len(raw_cfg_bytes) == cfg_meta["size"] and sha256_digest(raw_cfg_bytes) == cfg_meta["digest"], workload_id, "oci-chain-mismatch", f"Raw config bytes for '{plat_key}' do not match recorded digest/size.")
        cfg_doc = parse_strict_json_bytes(raw_cfg_bytes, workload_id, "oci-config-invalid")
        require(isinstance(cfg_doc, dict), workload_id, "oci-config-invalid", f"Raw config JSON for '{plat_key}' must be an object.")
        expected_os, expected_arch = plat_key.split("/")
        require(cfg_doc.get("os") == expected_os and cfg_doc.get("architecture") == expected_arch, workload_id, "oci-chain-mismatch", f"Config platform for '{plat_key}' disagrees with index descriptor.")

        cfg_inner = cfg_doc.get("config")
        labels = cfg_inner.get("Labels") if isinstance(cfg_inner, dict) else None
        require(isinstance(labels, dict), workload_id, "provenance-label-mismatch", f"Child '{plat_key}' config missing Labels.")
        require(labels.get("org.opencontainers.image.source") == CANONICAL_REPO_URL, workload_id, "provenance-label-mismatch", f"Child '{plat_key}' org.opencontainers.image.source mismatch.")
        require(labels.get("org.opencontainers.image.revision") == source_sha, workload_id, "provenance-label-mismatch", f"Child '{plat_key}' org.opencontainers.image.revision mismatch.")
        require(labels.get("org.opencontainers.image.version") == version, workload_id, "provenance-label-mismatch", f"Child '{plat_key}' org.opencontainers.image.version mismatch.")
        require(labels.get("org.opencontainers.image.url") in expected_release_urls, workload_id, "provenance-label-mismatch", f"Child '{plat_key}' org.opencontainers.image.url mismatch.")
        require(labels.get("org.opencontainers.image.documentation") == expected_doc_url, workload_id, "provenance-label-mismatch", f"Child '{plat_key}' org.opencontainers.image.documentation mismatch.")
        created_label = labels.get("org.opencontainers.image.created")
        parse_rfc3339_utc(created_label, workload_id, "provenance-label-mismatch", f"{plat_key} org.opencontainers.image.created")
        require(labels.get("org.opencontainers.artifact.created") == created_label, workload_id, "provenance-label-mismatch", f"Child '{plat_key}' org.opencontainers.artifact.created disagrees with image.created.")
        observed_created_values.add(str(created_label))

        # Smoke verification bound to exact immutable child manifest digest.
        require(
            isinstance(smoke, dict) and set(smoke.keys()) == {"digest", "endpoint", "httpStatus", "status", "startedAt", "endedAt"},
            workload_id,
            "smoke-evidence-invalid",
            f"Child '{plat_key}' smoke record keys must match closed schema.",
        )
        require(smoke["digest"] == man_meta["digest"], workload_id, "smoke-evidence-invalid", f"Child '{plat_key}' smoke must target exact immutable child manifest digest.")
        require(smoke["endpoint"] == "/alive", workload_id, "smoke-evidence-invalid", f"Child '{plat_key}' smoke endpoint must be /alive.")
        require(is_plain_int(smoke["httpStatus"]) and smoke["httpStatus"] == 200 and smoke["status"] == "passed", workload_id, "smoke-evidence-failed", f"Child '{plat_key}' immutable-child health smoke must pass with HTTP 200.")
        started = parse_rfc3339_utc(smoke["startedAt"], workload_id, "smoke-evidence-invalid", f"{plat_key} smoke.startedAt")
        ended = parse_rfc3339_utc(smoke["endedAt"], workload_id, "smoke-evidence-invalid", f"{plat_key} smoke.endedAt")
        require(started <= ended and (ended - started) <= dt.timedelta(minutes=15), workload_id, "smoke-evidence-invalid", f"Child '{plat_key}' smoke window is invalid or unbounded.")

        child_manifest_digests[plat_key] = man_meta["digest"]
        child_config_digests[plat_key] = cfg_meta["digest"]

    require(len(observed_created_values) == 1, workload_id, "mixed-lineage", "Both platform configs must share one publisher-owned creation timestamp.")
    all_chain_digests = [idx_meta["digest"], *child_manifest_digests.values(), *child_config_digests.values()]
    require(len(all_chain_digests) == len(set(all_chain_digests)), workload_id, "oci-chain-mismatch", "Index, child manifest, and config digests must all be distinct.")

    if expected_digest is not None:
        require(SHA256_DIGEST_RE.fullmatch(expected_digest) is not None, workload_id, "digest-malformed", "Proposed digest must be sha256:<64 lowercase hex>.")
        if expected_digest in child_manifest_digests.values():
            raise ImagePolicyError(workload_id, "child-manifest-digest-forbidden", "Production workload must reference the multi-platform OCI index digest, not a single-platform child manifest digest.")
        if expected_digest in child_config_digests.values():
            raise ImagePolicyError(workload_id, "config-digest-forbidden", "Production workload must reference the OCI index digest, not an image config digest.")
        if expected_digest != idx_meta["digest"]:
            raise ImagePolicyError(workload_id, "digest-mismatch", "Proposed digest is outside the validated ReleaseIdentity index chain.")

    return {
        "status": "valid",
        "workloadId": workload_id,
        "repository": img["repository"],
        "version": version,
        "sourceSha": source_sha,
        "indexDigest": idx_meta["digest"],
        "immutableReference": f"{img['repository']}@{idx_meta['digest']}",
        "childDigests": child_manifest_digests,
        "configDigests": child_config_digests,
        "releaseIdentitySha256": identity_sha256,
        "codec": codec["id"],
        "lifecycleState": lifecycle_state,
        "externalAuthorization": ext_auth,
        "productionAuthorityGranted": False,
    }


def _resolve_workload_id(name: str, matrix_workloads: dict[str, dict]) -> str | None:
    if name in matrix_workloads:
        return name
    if name in SERVICE_ALIASES and SERVICE_ALIASES[name] in matrix_workloads:
        return SERVICE_ALIASES[name]
    if name.endswith("-dapr") and "daprd" in matrix_workloads:
        return "daprd"
    stripped = name.removesuffix("-deployment")
    if stripped in matrix_workloads:
        return stripped
    if stripped in SERVICE_ALIASES and SERVICE_ALIASES[stripped] in matrix_workloads:
        return SERVICE_ALIASES[stripped]
    return None


def _validate_container_image_for_workload(
    workload_name: str,
    raw_image: object,
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
) -> dict:
    """Validate one container/service image against the matrix and validated ReleaseIdentity."""
    policy = matrix["policy"]
    workloads = {item["id"]: item for item in matrix["workloads"]}
    approved_registries = set(policy["approvedRegistries"])
    rejected_releases = set(policy["rejectedEventStoreReleases"])

    wid = _resolve_workload_id(workload_name, workloads)
    if wid is None:
        raise ImagePolicyError(workload_name, "unmapped-workload", f"Workload '{workload_name}' is absent from the canonical immutable image matrix.")
    entry = workloads[wid]
    posture = entry["productionPosture"]

    if posture == "blocked-unreleased":
        raise ImagePolicyError(
            workload_name,
            "release-ownership",
            f"EventStore workload '{wid}' is not an externally released artifact (missing HexalithPublishContainer, AD-22 mapping, and multi-platform ReleaseIdentity).",
        )
    if posture == "excluded-non-production":
        raise ImagePolicyError(
            workload_name,
            "non-production-workload",
            f"Workload '{wid}' is non-production/dev-only and must be removed from production overlays.",
        )
    if posture == "externalized-platform-contract":
        raise ImagePolicyError(
            workload_name,
            "externalized-workload",
            f"Workload '{wid}' is externalized to a platform-owned contract and cannot be embedded via EventStore overlay.",
        )

    if posture == "release-identity-digest-required":
        if wid not in provenance_by_workload:
            raise ImagePolicyError(workload_name, "release-identity-missing", f"No validated ReleaseIdentity provenance supplied for '{wid}'.")
        prov = provenance_by_workload[wid]
        repo, digest = parse_production_image_reference(
            raw_image,
            resource=workload_name,
            approved_registries=approved_registries,
            expected_repository=prov["repository"],
            rejected_releases=rejected_releases,
        )
        if digest in prov["childDigests"].values():
            raise ImagePolicyError(workload_name, "child-manifest-digest-forbidden", "Production manifest must reference the OCI image-index digest, not a platform child manifest digest.")
        if digest in prov["configDigests"].values():
            raise ImagePolicyError(workload_name, "config-digest-forbidden", "Production manifest must reference the OCI image-index digest, not an image config digest.")
        if digest != prov["indexDigest"]:
            raise ImagePolicyError(workload_name, "digest-mismatch", "Workload image digest does not match the validated ReleaseIdentity OCI index digest.")
        return {
            "resource": workload_name,
            "workloadId": wid,
            "image": f"{repo}@{digest}",
            "digest": digest,
            "releaseIdentitySha256": prov["releaseIdentitySha256"],
            "lifecycleState": prov["lifecycleState"],
        }

    # Third-party runtime image.
    repo, digest = parse_production_image_reference(
        raw_image,
        resource=workload_name,
        approved_registries=approved_registries,
        expected_repository=entry["repository"],
        rejected_releases=rejected_releases,
    )
    expected_ref = entry["requiredProductionDigest"]
    if f"{repo}@{digest}" != expected_ref:
        raise ImagePolicyError(
            workload_name,
            "third-party-pin-mismatch",
            f"Third-party runtime image does not match approved matrix digest pin for '{wid}'.",
        )
    return {
        "resource": workload_name,
        "workloadId": wid,
        "image": expected_ref,
        "digest": digest,
        "releaseIdentitySha256": None,
        "lifecycleState": "pinned-third-party",
    }


def _validate_compose_sidecar_owner(svc_name: str, workloads: dict[str, dict], *, apply_mode: bool) -> bool:
    """Validate a `<owner>-dapr` sidecar owner; returns True if it should be stripped in apply_mode."""
    owner = svc_name.removesuffix("-dapr")
    owner_wid = _resolve_workload_id(owner, workloads)
    if owner_wid is None:
        raise ImagePolicyError(svc_name, "unmapped-workload", f"Sidecar '{svc_name}' references unmapped owner workload '{owner}'.")
    owner_posture = workloads[owner_wid]["productionPosture"]
    if owner_posture in ("blocked-unreleased", "excluded-non-production"):
        if apply_mode:
            return True
        raise ImagePolicyError(svc_name, "non-production-workload", f"Sidecar '{svc_name}' belongs to non-production/unreleased workload '{owner_wid}'.")
    if owner_posture == "externalized-platform-contract":
        raise ImagePolicyError(svc_name, "externalized-workload", f"Sidecar '{svc_name}' belongs to externalized workload '{owner_wid}'.")
    if owner_posture != "release-identity-digest-required":
        raise ImagePolicyError(svc_name, "unmapped-workload", f"Sidecar '{svc_name}' owner '{owner_wid}' is not an eligible application workload.")
    return False


def process_docker_compose(
    docs: list[object],
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
    apply_mode: bool,
) -> tuple[list[object], list[dict]]:
    require(len(docs) == 1 and isinstance(docs[0], dict), "docker-compose", "overlay-schema", "Docker Compose input must be a single YAML document.")
    doc = deepcopy(docs[0])
    services = doc.get("services")
    require(isinstance(services, dict) and bool(services), "docker-compose", "overlay-schema", "Docker Compose document must define services.")
    workloads = {item["id"]: item for item in matrix["workloads"]}

    if apply_mode:
        for svc_name in list(services.keys()):
            if svc_name.endswith("-dapr"):
                if _validate_compose_sidecar_owner(svc_name, workloads, apply_mode=True):
                    services.pop(svc_name)
                    continue
                services[svc_name]["image"] = workloads["daprd"]["requiredProductionDigest"]
                continue
            wid = _resolve_workload_id(svc_name, workloads)
            if wid is not None and workloads[wid]["productionPosture"] in ("blocked-unreleased", "excluded-non-production"):
                services.pop(svc_name)
                continue
            if wid is not None:
                entry = workloads[wid]
                if entry["productionPosture"] == "release-identity-digest-required":
                    require(wid in provenance_by_workload, svc_name, "release-identity-missing", f"No validated ReleaseIdentity supplied for '{wid}'.")
                    services[svc_name]["image"] = provenance_by_workload[wid]["immutableReference"]
                elif entry["productionPosture"] == "pinned-third-party-digest-required":
                    services[svc_name]["image"] = entry["requiredProductionDigest"]

    require("eventstore" in services, "eventstore", "workload-missing", "Production Docker Compose overlay must include the eventstore service.")
    verified: list[dict] = []
    for svc_name, svc in services.items():
        require(isinstance(svc, dict), svc_name, "overlay-schema", "Compose service entry must be a mapping.")
        if svc_name.endswith("-dapr"):
            _validate_compose_sidecar_owner(svc_name, workloads, apply_mode=False)
        verified.append(
            _validate_container_image_for_workload(
                svc_name,
                svc.get("image"),
                matrix=matrix,
                provenance_by_workload=provenance_by_workload,
            )
        )
    return [doc], verified


def process_kubernetes_manifests(
    docs: list[object],
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
    apply_mode: bool,
) -> tuple[list[object], list[dict]]:
    workloads = {item["id"]: item for item in matrix["workloads"]}
    out_docs: list[object] = []
    verified: list[dict] = []
    saw_eventstore = False

    for raw_doc in docs:
        if raw_doc is None:
            continue
        require(isinstance(raw_doc, dict), "kubernetes", "overlay-schema", "Kubernetes manifest document must be a mapping.")
        kind = raw_doc.get("kind")
        require(kind != "List", "kubernetes", "overlay-schema", "Unexpanded Kubernetes List manifests are rejected.")
        if kind == "Pod":
            doc = deepcopy(raw_doc)
            pod_spec = doc.get("spec")
            meta_name = str(doc.get("metadata", {}).get("name", ""))
        elif kind == "CronJob":
            doc = deepcopy(raw_doc)
            pod_spec = doc.get("spec", {}).get("jobTemplate", {}).get("spec", {}).get("template", {}).get("spec")
            meta_name = str(doc.get("metadata", {}).get("name", ""))
        elif kind in ("Deployment", "StatefulSet", "DaemonSet", "Job", "ReplicaSet"):
            doc = deepcopy(raw_doc)
            pod_spec = doc.get("spec", {}).get("template", {}).get("spec")
            meta_name = str(doc.get("metadata", {}).get("name", ""))
        else:
            out_docs.append(deepcopy(raw_doc))
            continue

        require(isinstance(pod_spec, dict), meta_name or "kubernetes", "overlay-schema", "Pod template spec is missing.")
        wid = _resolve_workload_id(meta_name, workloads)
        if apply_mode and wid is not None and workloads[wid]["productionPosture"] in ("blocked-unreleased", "excluded-non-production"):
            continue
        if wid is not None:
            dep_posture = workloads[wid]["productionPosture"]
            if dep_posture == "blocked-unreleased":
                raise ImagePolicyError(meta_name, "release-ownership", f"EventStore workload '{wid}' is not an externally released artifact.")
            if dep_posture == "excluded-non-production":
                raise ImagePolicyError(meta_name, "non-production-workload", f"Workload '{wid}' is non-production/dev-only and must be removed from production overlays.")
            if dep_posture == "externalized-platform-contract":
                raise ImagePolicyError(meta_name, "externalized-workload", f"Workload '{wid}' is externalized to a platform-owned contract and cannot be embedded via EventStore overlay.")

        all_containers = []
        for list_key in ("initContainers", "containers"):
            c_list = pod_spec.get(list_key)
            if c_list is None:
                continue
            require(isinstance(c_list, list), meta_name or "kubernetes", "overlay-schema", f"{list_key} must be a list.")
            for container in c_list:
                require(isinstance(container, dict), meta_name or "kubernetes", "overlay-schema", "Container entry must be a mapping.")
                all_containers.append(container)

        require(bool(all_containers), meta_name or "kubernetes", "overlay-schema", "Workload must define at least one container.")
        for container in all_containers:
            raw_c_name = str(container.get("name", "")).strip()
            direct_c_wid = _resolve_workload_id(raw_c_name, workloads) if raw_c_name else None
            # Only fall back to Deployment metadata name when there is a single unnamed container.
            if direct_c_wid is not None:
                c_wid = direct_c_wid
                target_name = raw_c_name
            elif not raw_c_name and len(all_containers) == 1:
                c_wid = wid
                target_name = meta_name or "container"
            else:
                c_wid = None
                target_name = raw_c_name or meta_name or "container"

            if apply_mode:
                if c_wid is None:
                    raise ImagePolicyError(target_name, "unmapped-workload", f"Container '{target_name}' is absent from the canonical immutable image matrix.")
                entry = workloads[c_wid]
                if entry["productionPosture"] == "release-identity-digest-required":
                    require(c_wid in provenance_by_workload, target_name, "release-identity-missing", f"No validated ReleaseIdentity supplied for '{c_wid}'.")
                    container["image"] = provenance_by_workload[c_wid]["immutableReference"]
                elif entry["productionPosture"] == "pinned-third-party-digest-required":
                    container["image"] = entry["requiredProductionDigest"]
            result = _validate_container_image_for_workload(
                target_name,
                container.get("image"),
                matrix=matrix,
                provenance_by_workload=provenance_by_workload,
            )
            if result["workloadId"] == "eventstore":
                saw_eventstore = True
            verified.append(result)
        out_docs.append(doc)

    require(saw_eventstore, "eventstore", "workload-missing", "Production Kubernetes overlay must include the eventstore workload.")
    return out_docs, verified


def check_helm_values(
    text: str,
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
) -> list[dict]:
    """Validate Aspire-generated Helm values.yaml image parameters before template rendering."""
    docs = load_yaml_docs(text, "helm-values", "overlay-schema")
    require(len(docs) == 1 and isinstance(docs[0], dict), "helm-values", "overlay-schema", "Helm values must be a single YAML mapping.")
    params = docs[0].get("parameters")
    require(isinstance(params, dict) and bool(params), "helm-values", "overlay-schema", "Helm values must contain a parameters section.")
    verified: list[dict] = []
    saw_eventstore = False
    for section_key, section in params.items():
        if not isinstance(section, dict):
            continue
        for key, value in section.items():
            if key.endswith("_image"):
                workload_name = key.removesuffix("_image").replace("_", "-")
                res = _validate_container_image_for_workload(
                    workload_name,
                    value,
                    matrix=matrix,
                    provenance_by_workload=provenance_by_workload,
                )
                if res["workloadId"] == "eventstore":
                    saw_eventstore = True
                verified.append(res)
    require(saw_eventstore, "eventstore", "workload-missing", "Helm values must declare a validated eventstore_image digest.")
    return verified


def check_docker_env(
    text: str,
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
) -> list[dict]:
    """Validate Docker Compose .env image variables before compose interpolation."""
    verified: list[dict] = []
    saw_eventstore = False
    for line_no, raw_line in enumerate(text.splitlines(), start=1):
        line = raw_line.strip()
        if not line or line.startswith("#"):
            continue
        require("=" in line, f".env:{line_no}", "overlay-schema", "Invalid .env assignment line.")
        key, value = line.split("=", 1)
        key = key.strip()
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1] and value[0] in ("'", '"'):
            value = value[1:-1]
        if key.endswith("_IMAGE"):
            workload_name = key.removesuffix("_IMAGE").lower().replace("_", "-")
            res = _validate_container_image_for_workload(
                workload_name,
                value,
                matrix=matrix,
                provenance_by_workload=provenance_by_workload,
            )
            if res["workloadId"] == "eventstore":
                saw_eventstore = True
            verified.append(res)
    require(saw_eventstore, "eventstore", "variable-missing", "Docker Compose .env must set EVENTSTORE_IMAGE to a validated digest.")
    return verified


def _strip_bicep_comments(text: str) -> str:
    """Remove // and /* ... */ comments while respecting single-quoted Bicep string literals."""
    out: list[str] = []
    i, n = 0, len(text)
    in_str = False
    while i < n:
        ch = text[i]
        if in_str:
            out.append(ch)
            if ch == "\\" and i + 1 < n:
                out.append(text[i + 1])
                i += 2
                continue
            if ch == "'":
                in_str = False
            i += 1
            continue
        if ch == "'":
            in_str = True
            out.append(ch)
            i += 1
            continue
        if ch == "/" and i + 1 < n and text[i + 1] == "/":
            while i < n and text[i] != "\n":
                i += 1
            continue
        if ch == "/" and i + 1 < n and text[i + 1] == "*":
            end = text.find("*/", i + 2)
            require(end != -1, "bicepparam", "overlay-schema", "Unterminated /* block comment in .bicepparam.")
            out.append(" ")
            i = end + 2
            continue
        out.append(ch)
        i += 1
    require(not in_str, "bicepparam", "overlay-schema", "Unterminated string literal in .bicepparam.")
    return "".join(out)


def parse_bicepparam(text: str) -> dict[str, str]:
    """Parse scalar param assignments (single- and multi-line) from a .bicepparam file."""
    cleaned = _strip_bicep_comments(text)
    params: dict[str, str] = {}
    i, n = 0, len(cleaned)
    while i < n:
        while i < n and cleaned[i].isspace():
            i += 1
        if i >= n:
            break
        if cleaned.startswith("using", i) and (i + 5 == n or cleaned[i + 5].isspace()):
            newline = cleaned.find("\n", i)
            i = n if newline == -1 else newline + 1
            continue
        m_param = re.match(r"param\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*", cleaned[i:])
        require(m_param is not None, "bicepparam", "overlay-schema", "Unrecognized statement in .bicepparam.")
        key = m_param.group(1)
        require(key not in params, f"bicepparam:{key}", "overlay-schema", f"Duplicate Bicep parameter '{key}'.")
        i += m_param.end()
        require(i < n, f"bicepparam:{key}", "overlay-schema", f"Missing value for Bicep parameter '{key}'.")
        if cleaned[i] == "'":
            j = i + 1
            val_chars: list[str] = []
            while j < n and cleaned[j] != "'":
                if cleaned[j] == "\\" and j + 1 < n:
                    val_chars.append(cleaned[j + 1])
                    j += 2
                    continue
                val_chars.append(cleaned[j])
                j += 1
            require(j < n and cleaned[j] == "'", f"bicepparam:{key}", "overlay-schema", f"Unterminated string for Bicep parameter '{key}'.")
            params[key] = "".join(val_chars)
            i = j + 1
        else:
            newline = cleaned.find("\n", i)
            end = n if newline == -1 else newline
            params[key] = cleaned[i:end].strip()
            i = end + 1
    return params


def check_aca_parameters(
    params: dict[str, object],
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
) -> list[dict]:
    """Validate Azure Container Apps Bicep image parameters (bicepparam or JSON object)."""
    verified: list[dict] = []
    saw_eventstore = False
    for key, value in params.items():
        lower = key.lower()
        normalized = lower.replace("-", "_")
        if "imagetag" in lower or "image_tag" in normalized:
            raise ImagePolicyError(
                key,
                "mutable-or-tag-reference",
                f"ACA parameter '{key}' selects a mutable image tag instead of an immutable digest container image reference.",
            )
        workload_name: str | None = None
        if normalized.endswith("_containerimage"):
            workload_name = normalized.removesuffix("_containerimage").replace("_", "-")
        elif lower.endswith("containerimage") and lower != "containerimage":
            # Support camelCase variants such as eventstoreContainerImage.
            workload_name = re.sub(r"([a-z0-9])([A-Z])", r"\1-\2", key[: -len("containerimage")]).lower().strip("_-")
        elif normalized.endswith("_image"):
            workload_name = normalized.removesuffix("_image").replace("_", "-")
        if workload_name is not None:
            res = _validate_container_image_for_workload(
                workload_name,
                value,
                matrix=matrix,
                provenance_by_workload=provenance_by_workload,
            )
            if res["workloadId"] == "eventstore":
                saw_eventstore = True
            verified.append(res)
    require(saw_eventstore, "eventstore", "variable-missing", "ACA deployment parameters must bind eventstore_containerimage to a validated digest.")
    return verified


def _extract_observed_runtime_image(image_id: object, resource: str) -> tuple[str, str]:
    require(is_nonempty_str(image_id), resource, "runtime-identity-missing", "Observed runtime imageID is missing or empty.")
    text = str(image_id)
    for prefix in ("docker-pullable://", "containerd://"):
        if text.startswith(prefix):
            text = text[len(prefix):]
            break
    require("@" in text, resource, "runtime-identity-discrepancy", "Observed runtime imageID does not include an immutable @sha256 digest.")
    repo, digest = text.split("@", 1)
    require(SHA256_DIGEST_RE.fullmatch(digest) is not None, resource, "runtime-identity-discrepancy", "Observed runtime imageID digest is malformed.")
    return repo, digest


def verify_runtime_conformance(
    observation: dict,
    *,
    matrix: dict,
    provenance_by_workload: dict[str, dict],
) -> dict:
    """Inspect deployed runtime conformance against approved index/child chains and deployment records (AC7)."""
    require(isinstance(observation, dict), "runtime-observation", "runtime-schema", "Runtime observation must be a JSON object.")
    require(
        set(observation.keys()) == {"deploymentRecord", "workloads"},
        "runtime-observation",
        "runtime-schema",
        "Runtime observation keys must be deploymentRecord and workloads.",
    )
    record = observation["deploymentRecord"]
    expected_record_keys = {
        "recordId",
        "environment",
        "timestamp",
        "authorizedDeploymentRecord",
        "lifecycleState",
        "supersededRecordId",
    }
    require(
        isinstance(record, dict) and set(record.keys()) == expected_record_keys,
        "deployment-record",
        "deployment-record-invalid",
        "deploymentRecord keys must match closed schema.",
    )
    require(is_nonempty_str(record["recordId"]), "deployment-record", "deployment-record-invalid", "recordId is required.")
    require(is_nonempty_str(record["environment"]), "deployment-record", "deployment-record-invalid", "environment is required.")
    parse_rfc3339_utc(record["timestamp"], "deployment-record", "deployment-record-invalid", "deploymentRecord.timestamp")
    auth_record = _validate_external_authorization(record["authorizedDeploymentRecord"], "deployment-record", "authority-missing")
    require(record["lifecycleState"] in ("deployed", "verified"), "deployment-record", "lifecycle-invalid", "Runtime inspection requires a deployed or verified deployment record.")
    if record["supersededRecordId"] is not None:
        require(
            is_nonempty_str(record["supersededRecordId"]) and record["supersededRecordId"] != record["recordId"],
            "deployment-record",
            "deployment-record-invalid",
            "supersededRecordId must differ from recordId.",
        )

    observed_workloads = observation["workloads"]
    require(isinstance(observed_workloads, list) and bool(observed_workloads), "runtime-observation", "runtime-schema", "workloads must be a non-empty list.")
    for wid, prov in provenance_by_workload.items():
        require(
            prov.get("lifecycleState") != "prepared" and prov.get("externalAuthorization") is not None,
            wid,
            "authority-missing",
            f"Prepared-only ReleaseIdentity for '{wid}' lacks external authorization and cannot establish verified runtime conformance.",
        )
    workloads_matrix = {item["id"]: item for item in matrix["workloads"]}
    verified_entries: list[dict] = []

    for item in observed_workloads:
        require(isinstance(item, dict), "runtime-observation", "runtime-schema", "Workload observation must be an object.")
        require(
            set(item.keys()) == {"workload", "platform", "requestedImage", "controllerStatus", "observedImageId"},
            str(item.get("workload", "unknown")),
            "runtime-schema",
            "Workload observation keys must match closed schema.",
        )
        wname = str(item["workload"])
        platform = item["platform"]
        require(platform in ("linux/amd64", "linux/arm64"), wname, "runtime-platform-invalid", "Observed platform must be linux/amd64 or linux/arm64.")

        # 1. Requested manifest text must itself pass production immutable image validation.
        req_checked = _validate_container_image_for_workload(
            wname,
            item["requestedImage"],
            matrix=matrix,
            provenance_by_workload=provenance_by_workload,
        )
        wid = req_checked["workloadId"]
        approved_index_digest = req_checked["digest"]
        approved_repo = req_checked["image"].split("@", 1)[0]

        # 2. Controller status must be genuinely converged — never flattened when degraded/stale.
        status = item["controllerStatus"]
        require(
            isinstance(status, dict)
            and set(status.keys()) == {"ready", "phase", "observedGeneration", "generation", "updatedReplicas", "replicas"},
            wname,
            "controller-status-discrepancy",
            "controllerStatus keys must match closed schema.",
        )
        require(
            status["ready"] is True
            and status["phase"] == "Running"
            and is_plain_int(status["generation"])
            and is_plain_int(status["observedGeneration"])
            and status["observedGeneration"] == status["generation"]
            and is_plain_int(status["replicas"])
            and is_plain_int(status["updatedReplicas"])
            and status["replicas"] >= 1
            and status["updatedReplicas"] == status["replicas"],
            wname,
            "controller-status-discrepancy",
            "Controller status is not converged/ready; discrepancies cannot be flattened into verified state.",
        )

        # 3. Observed runtime imageID must resolve to exact approved index OR recorded platform child.
        obs_repo, obs_digest = _extract_observed_runtime_image(item["observedImageId"], wname)
        require(obs_repo == approved_repo, wname, "runtime-identity-discrepancy", f"Observed runtime repository '{obs_repo}' disagrees with approved repository '{approved_repo}'.")

        allowed_runtime_digests = {approved_index_digest}
        other_platform_children: set[str] = set()
        config_digests: set[str] = set()
        release_identity_sha = None
        if wid in provenance_by_workload:
            prov = provenance_by_workload[wid]
            release_identity_sha = prov["releaseIdentitySha256"]
            for plat_key, child_dig in prov["childDigests"].items():
                if plat_key == platform:
                    allowed_runtime_digests.add(child_dig)
                else:
                    other_platform_children.add(child_dig)
            config_digests.update(prov["configDigests"].values())
        else:
            pinned_children = workloads_matrix[wid].get("pinnedChildren") or {}
            for plat_key, child_dig in pinned_children.items():
                if plat_key == platform:
                    allowed_runtime_digests.add(child_dig)
                else:
                    other_platform_children.add(child_dig)

        if obs_digest in config_digests:
            raise ImagePolicyError(wname, "config-digest-forbidden", "Observed runtime digest matches an image config digest rather than an index or child manifest.")
        if obs_digest in other_platform_children:
            raise ImagePolicyError(wname, "runtime-platform-child-mismatch", f"Observed runtime child digest belongs to a different platform than '{platform}'.")
        if obs_digest not in allowed_runtime_digests:
            raise ImagePolicyError(wname, "runtime-identity-discrepancy", "Observed runtime imageID digest is outside the approved OCI index/child chain.")

        verified_entries.append({
            "workload": wname,
            "workloadId": wid,
            "platform": platform,
            "requestedImage": req_checked["image"],
            "approvedIndexDigest": approved_index_digest,
            "observedRuntimeDigest": obs_digest,
            "matchedAs": "index" if obs_digest == approved_index_digest else f"recorded-child:{platform}",
            "releaseIdentitySha256": release_identity_sha,
        })

    observed_ids = {entry["workloadId"] for entry in verified_entries}
    missing_provenance_workloads = sorted(set(provenance_by_workload.keys()) - observed_ids)
    require(
        not missing_provenance_workloads,
        missing_provenance_workloads[0] if missing_provenance_workloads else "runtime-observation",
        "workload-missing",
        f"Runtime observation omits required provenance workload(s): {missing_provenance_workloads}.",
    )

    return {
        "status": "verified",
        "lifecycleState": "verified",
        "environment": record["environment"],
        "deploymentRecordId": record["recordId"],
        "supersededRecordId": record["supersededRecordId"],
        "timestamp": record["timestamp"],
        "authorizedDeploymentRecord": auth_record,
        "workloads": verified_entries,
    }


def validate_rollback(
    request: dict,
    *,
    matrix: dict,
    target_provenance: dict,
    post_rollout_observation: dict | None = None,
) -> dict:
    """Validate immutable rollback plan, compatibility posture, new deployment record, and optional runtime readback (AC8)."""
    require(isinstance(request, dict), "rollback", "rollback-schema", "Rollback request must be a JSON object.")
    expected_keys = {
        "newDeploymentRecordId",
        "supersededDeploymentRecordId",
        "environment",
        "workload",
        "targetImage",
        "operator",
        "reason",
        "timestamp",
        "authorizedDeploymentRecord",
        "tagMutationAttempted",
        "compatibilityPosture",
    }
    require(set(request.keys()) == expected_keys, "rollback", "rollback-schema", "Rollback request keys must match closed schema.")

    workload = str(request["workload"])
    require(is_nonempty_str(request["newDeploymentRecordId"]), workload, "rollback-schema", "newDeploymentRecordId is required.")
    require(is_nonempty_str(request["supersededDeploymentRecordId"]), workload, "rollback-schema", "supersededDeploymentRecordId is required.")
    require(
        request["newDeploymentRecordId"] != request["supersededDeploymentRecordId"],
        workload,
        "deployment-record-invalid",
        "Rollback must create a new attributable deployment record distinct from the superseded record.",
    )
    require(is_nonempty_str(request["environment"]), workload, "rollback-schema", "environment is required.")
    require(is_nonempty_str(request["operator"]), workload, "rollback-schema", "operator attribution is required.")
    require(is_nonempty_str(request["reason"]), workload, "rollback-schema", "rollback reason is required.")
    parse_rfc3339_utc(request["timestamp"], workload, "rollback-schema", "rollback.timestamp")
    auth_record = _validate_external_authorization(request["authorizedDeploymentRecord"], workload, "authority-missing")

    require(
        request["tagMutationAttempted"] is False,
        workload,
        "historical-tag-mutation-forbidden",
        "Rollback must never retag, delete, overwrite, or re-resolve a historical release tag.",
    )

    # Target provenance must itself be externally authorized (never prepared-only).
    require(
        target_provenance.get("lifecycleState") != "prepared" and target_provenance.get("externalAuthorization") is not None,
        target_provenance.get("workloadId", workload),
        "authority-missing",
        "Rollback target ReleaseIdentity is prepared-only and lacks external authorization.",
    )

    # Validate target image against prior validated ReleaseIdentity (rejecting tags, v3.94.1, child/config digests).
    checked_target = _validate_container_image_for_workload(
        workload,
        request["targetImage"],
        matrix=matrix,
        provenance_by_workload={target_provenance["workloadId"]: target_provenance},
    )
    require(
        checked_target["workloadId"] == target_provenance["workloadId"],
        workload,
        "mixed-lineage",
        f"Rollback request workload '{checked_target['workloadId']}' does not match target ReleaseIdentity workload '{target_provenance['workloadId']}'.",
    )

    # Validate retained compatible configuration and schema/downgrade posture.
    compat = request["compatibilityPosture"]
    require(
        isinstance(compat, dict)
        and set(compat.keys()) == {"configurationDigest", "migrationPosture", "schemaDowngradeEvidence"},
        workload,
        "rollback-compatibility-evidence-missing",
        "compatibilityPosture must specify configurationDigest, migrationPosture, and schemaDowngradeEvidence.",
    )
    require(
        isinstance(compat["configurationDigest"], str) and SHA256_HEX_RE.fullmatch(compat["configurationDigest"]) is not None,
        workload,
        "rollback-compatibility-evidence-missing",
        "Retained compatible configurationDigest must be 64 lowercase hex.",
    )
    require(is_nonempty_str(compat["migrationPosture"]), workload, "rollback-compatibility-evidence-missing", "migrationPosture description is required.")
    downgrade = compat["schemaDowngradeEvidence"]
    require(
        isinstance(downgrade, dict) and set(downgrade.keys()) == {"status", "evidenceReference", "evidenceSha256"},
        workload,
        "rollback-compatibility-evidence-missing",
        "Rollback safety cannot be claimed without structured schemaDowngradeEvidence.",
    )
    require(
        downgrade["status"] in ("verified", "compatible-no-schema-change"),
        workload,
        "rollback-compatibility-evidence-missing",
        "Rollback blocked: schema/downgrade compatibility evidence is absent or unproven.",
    )
    require(is_nonempty_str(downgrade["evidenceReference"]), workload, "rollback-compatibility-evidence-missing", "schemaDowngradeEvidence.evidenceReference is required.")
    require(
        isinstance(downgrade["evidenceSha256"], str) and SHA256_HEX_RE.fullmatch(downgrade["evidenceSha256"]) is not None,
        workload,
        "rollback-compatibility-evidence-missing",
        "schemaDowngradeEvidence.evidenceSha256 must be 64 lowercase hex.",
    )

    new_record = {
        "recordId": request["newDeploymentRecordId"],
        "supersededRecordId": request["supersededDeploymentRecordId"],
        "environment": request["environment"],
        "workload": workload,
        "targetImage": checked_target["image"],
        "targetDigest": checked_target["digest"],
        "targetVersion": target_provenance["version"],
        "releaseIdentitySha256": target_provenance["releaseIdentitySha256"],
        "operator": request["operator"],
        "reason": request["reason"],
        "timestamp": request["timestamp"],
        "authorizedDeploymentRecord": auth_record,
        "configurationDigest": compat["configurationDigest"],
        "schemaDowngradeEvidence": downgrade,
        "lifecycleState": "externally_authorized",
    }

    runtime_verification = None
    if post_rollout_observation is not None:
        obs_record = post_rollout_observation.get("deploymentRecord", {})
        require(
            isinstance(obs_record, dict)
            and obs_record.get("recordId") == request["newDeploymentRecordId"]
            and obs_record.get("supersededRecordId") == request["supersededDeploymentRecordId"]
            and obs_record.get("environment") == request["environment"]
            and obs_record.get("authorizedDeploymentRecord") == auth_record,
            workload,
            "deployment-record-invalid",
            "Post-rollout observation must bind the new rollback deployment record ID, superseded ID, environment, and authorizedDeploymentRecord.",
        )
        runtime_verification = verify_runtime_conformance(
            post_rollout_observation,
            matrix=matrix,
            provenance_by_workload={target_provenance["workloadId"]: target_provenance},
        )
        require(
            any(item["workloadId"] == target_provenance["workloadId"] for item in runtime_verification["workloads"]),
            workload,
            "workload-missing",
            "Post-rollout observation must include runtime image-ID verification for the rolled-back workload.",
        )
        new_record["lifecycleState"] = "verified"

    return {
        "status": "verified" if runtime_verification is not None else "ready-for-authorized-rollout",
        "lifecycleState": new_record["lifecycleState"],
        "deploymentRecord": new_record,
        "runtimeVerification": runtime_verification,
        "productionAuthorityGranted": False,
    }


def _has_tag_before_digest(ref: str) -> bool:
    """Return True if an image reference has a :tag (ignoring optional registry:port)."""
    target = ref.split("@", 1)[0]
    first_slash = target.find("/")
    path_part = target[first_slash + 1:] if first_slash >= 0 else target
    return ":" in path_part


def _is_forbidden_code_line(line: str, in_staging_block: bool) -> str | None:
    stripped = line.strip()
    if not stripped or stripped.startswith("#") or stripped.startswith("//"):
        return None
    if re.search(r"\bv?(?:3\.94\.1|3\.75\.0)\b", stripped):
        return "rejected-release-in-command"
    if re.search(r"staging-latest", stripped):
        return "staging-latest-in-command"
    if re.search(
        r"(?:image\s*[:=]|_image\s*:|_IMAGE\s*=|ImageTag\s*=|_containerimage\s*=|docker\s+(?:tag|push|pull)\s+|PublishContainer|kubectl\s+set\s+image|az\s+containerapp|^\s*tag\s*:)",
        stripped,
        re.IGNORECASE,
    ):
        if re.search(r"(:latest\b|['\"]latest['\"]|^\s*tag\s*:\s*['\"]?latest['\"]?\s*$)", stripped):
            return "latest-tag-in-command"
        if not in_staging_block:
            # In production code blocks, reject unpinned image/tag directives or tag+digest forms.
            m_img = re.match(r"^\s*(?:[a-z0-9_]+_)?image\s*:\s*['\"]?([^'\"\s]+)['\"]?\s*$", stripped, re.IGNORECASE)
            if m_img:
                val = m_img.group(1)
                if not UNRESOLVED_VAR_RE.fullmatch(val):
                    if "@sha256:" not in val or _has_tag_before_digest(val):
                        return "unpinned-image-in-production-block"
            if re.search(r"^\s*tag\s*:\s*['\"]?[A-Za-z0-9_.-]+['\"]?\s*$", stripped):
                return "mutable-helm-tag-in-production-block"
            if re.search(r"^\s*param\s+[A-Za-z0-9_]*(?:ImageTag|image_tag)\s*=", stripped, re.IGNORECASE):
                return "mutable-bicep-image-tag-param"
            m_bicep_img = re.match(
                r"^\s*param\s+[A-Za-z0-9_]*(?:_containerimage|ContainerImage)\s*=\s*['\"]?([^'\"\s]+)['\"]?\s*$",
                stripped,
                re.IGNORECASE,
            )
            if m_bicep_img:
                val = m_bicep_img.group(1)
                if "@sha256:" not in val or _has_tag_before_digest(val):
                    return "unpinned-bicep-image-in-production-block"
            m_env = re.match(
                r"^\s*(?:COMMANDAPI|EVENTSTORE|SAMPLE|EVENTSTORE_ADMIN|EVENTSTORE_ADMIN_UI|SAMPLE_API|SAMPLE_BLAZOR_UI)_IMAGE\s*=\s*['\"]?([^'\"\s]+)['\"]?\s*$",
                stripped,
            )
            if m_env:
                val = m_env.group(1)
                if "@sha256:" not in val or _has_tag_before_digest(val):
                    return "unpinned-env-image-in-production-block"
            if re.search(r"docker\s+(?:tag|push)\s+[^\s]+:[^\s@]+", stripped):
                return "tag-only-push-in-production-block"
            m_cmd_img = re.search(
                r"(?:docker\s+pull\s+|kubectl\s+set\s+image\s+\S+\s+\S+=|az\s+containerapp\s+\S+\s+[^\n]*--image(?:\s+|=))['\"]?([^'\"\s]+)['\"]?",
                stripped,
            )
            if m_cmd_img:
                val = m_cmd_img.group(1)
                if not UNRESOLVED_VAR_RE.fullmatch(val) and ("@sha256:" not in val or _has_tag_before_digest(val)):
                    return "unpinned-command-in-production-block"
            if re.search(r"-t:PublishContainer\b", stripped) and "ContainerArchiveOutputPath" not in stripped:
                return "unlabeled-publish-container-in-production-block"
    return None


STAGING_HEADING_MARKERS = (
    "staging/development-only",
    "staging/dev-only",
    "staging/dev only",
    "staging-only",
    "development-only",
    "non-production",
    "local cluster alternatives",
    "local builds",
)
STAGING_COMMENT_PREFIX_RE = re.compile(
    r"^(?:#|//)\s*(?:staging/development-only|staging/dev-only|staging/dev only|staging-only|development-only|non-production|local development-only|local dev-only)\b",
    re.IGNORECASE,
)


def collect_documentation_violations(repo_root: Path) -> tuple[list[str], list[dict[str, str]]]:
    """Collect all AC9 documentation/sample violations across tracked deployment and getting-started docs."""
    violations: list[dict[str, str]] = []
    scanned_files: list[str] = []

    for rel in DOC_SCAN_TARGETS:
        path = repo_root / rel
        if not path.is_file():
            violations.append({
                "resource": rel,
                "evidenceCategory": "documentation-missing",
                "message": f"Expected documentation/sample file is missing: {rel}.",
            })
            continue
        scanned_files.append(rel)
        text = path.read_text(encoding="utf-8")

        # Check required production guidance mentions.
        for token in DOC_REQUIRED_MENTIONS.get(rel, ()):
            if token not in text:
                violations.append({
                    "resource": rel,
                    "evidenceCategory": "documentation-guidance-missing",
                    "message": f"Required production image guidance marker '{token}' missing in {rel}.",
                })

        # Prose-level forbidden claim: claiming SemVer-only tags are immutable for production.
        if re.search(r"for production[^\n.]*either a SemVer tag", text, re.IGNORECASE):
            violations.append({
                "resource": rel,
                "evidenceCategory": "mutable-tag-promoted-as-production",
                "message": "Documentation claims SemVer tags alone satisfy production immutability (violates AD-11).",
            })

        # Non-markdown parameter files (.bicepparam, .yaml).
        if not rel.endswith(".md"):
            for idx, line in enumerate(text.splitlines(), start=1):
                reason = _is_forbidden_code_line(line, in_staging_block=False)
                if reason is not None:
                    violations.append({
                        "resource": f"{rel}:{idx}",
                        "evidenceCategory": reason,
                        "message": f"Forbidden mutable or rejected image reference in {rel}:{idx}.",
                    })
            continue

        # Markdown fenced-block scan (handles ordinary and blockquoted code fences).
        # Staging exemption is opt-in only via an explicit staging heading or opening comment line.
        lines = text.splitlines()
        in_fence = False
        fence_staging = False
        fence_first_nonempty = True
        active_heading = ""
        for idx, line in enumerate(lines, start=1):
            stripped = line.lstrip("> \t").strip()
            if stripped.startswith("```"):
                if not in_fence:
                    in_fence = True
                    fence_first_nonempty = True
                    heading_lower = active_heading.lower()
                    fence_staging = any(marker in heading_lower for marker in STAGING_HEADING_MARKERS)
                else:
                    in_fence = False
                    fence_staging = False
                    fence_first_nonempty = True
                continue

            if not in_fence:
                if stripped.startswith("#"):
                    active_heading = stripped.lstrip("#").strip()
                continue

            if not stripped:
                continue

            if fence_first_nonempty:
                fence_first_nonempty = False
                if STAGING_COMMENT_PREFIX_RE.match(stripped):
                    fence_staging = True
                    continue

            reason = _is_forbidden_code_line(stripped, in_staging_block=fence_staging)
            if reason is not None:
                violations.append({
                    "resource": f"{rel}:{idx}",
                    "evidenceCategory": reason,
                    "message": f"Copy-pastable production block contains forbidden image reference ({reason}) at {rel}:{idx}.",
                })

    return scanned_files, violations


def scan_documentation(repo_root: Path) -> dict:
    """Scan deployment and getting-started docs/samples for mutable production image regressions (AC9)."""
    scanned_files, violations = collect_documentation_violations(repo_root)
    if violations:
        first = violations[0]
        raise ImagePolicyError(
            first["resource"],
            first["evidenceCategory"],
            f"Documentation scan found {len(violations)} violation(s); first: {first['message']}",
        )

    return {
        "status": "valid",
        "scannedFiles": scanned_files,
        "violationCount": 0,
    }


def _load_provenance_map(
    evidence_dirs: list[str],
    *,
    matrix: dict,
    repo_root: Path,
) -> dict[str, dict]:
    result: dict[str, dict] = {}
    for raw_dir in evidence_dirs:
        prov = verify_provenance(Path(raw_dir), matrix=matrix, repo_root=repo_root)
        wid = prov["workloadId"]
        require(wid not in result, wid, "mixed-lineage", f"Duplicate ReleaseIdentity supplied for workload '{wid}'.")
        result[wid] = prov
    return result


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--matrix", type=Path, default=DEFAULT_MATRIX, help="Path to immutable-image-matrix.yaml")
    parser.add_argument("--repo-root", type=Path, default=ROOT, help="Repository root for live cross-checks")
    subparsers = parser.add_subparsers(dest="command", required=True)

    subparsers.add_parser("validate-matrix", help="Validate immutable-image-matrix.yaml against the repository")

    p_prov = subparsers.add_parser("verify-provenance", help="Verify retained raw OCI bytes and ReleaseIdentity")
    p_prov.add_argument("--evidence-dir", type=Path, required=True)
    p_prov.add_argument("--expected-digest", default=None)
    p_prov.add_argument("--expected-release-identity-sha256", default=None)

    for mode_name in ("apply", "check"):
        p_ov = subparsers.add_parser(mode_name, help=f"{mode_name.capitalize()} production image references on an overlay")
        targets = ("docker", "k8s") if mode_name == "apply" else ("docker", "k8s", "k8s-values", "docker-env", "aca")
        p_ov.add_argument("target", choices=targets)
        p_ov.add_argument("--evidence-dir", action="append", default=[], help="Validated ReleaseIdentity evidence directory (repeatable)")
        p_ov.add_argument("--params", type=Path, default=None, help="ACA .bicepparam or JSON parameter file (for check aca)")

    p_rt = subparsers.add_parser("verify-runtime", help="Verify deployed runtime image-ID conformance and deployment record")
    p_rt.add_argument("--evidence-dir", action="append", default=[], required=True)
    p_rt.add_argument("--observation", type=Path, required=True)

    p_rb = subparsers.add_parser("rollback", help="Validate immutable rollback target, compatibility posture, and optional post-rollout readback")
    p_rb.add_argument("--target-evidence-dir", type=Path, required=True)
    p_rb.add_argument("--request", type=Path, required=True)
    p_rb.add_argument("--post-rollout-observation", type=Path, default=None)

    subparsers.add_parser("scan-docs", help="Scan deployment and getting-started docs for mutable/rejected production image paths")

    args = parser.parse_args(argv)
    try:
        if args.command == "validate-matrix":
            summary = validate_matrix_against_repo(args.matrix, args.repo_root)
            print(json.dumps(summary, indent=2, sort_keys=True))
            return 0

        if args.command == "scan-docs":
            summary = scan_documentation(args.repo_root)
            print(json.dumps(summary, indent=2, sort_keys=True))
            return 0

        matrix = load_matrix(args.matrix)

        if args.command == "verify-provenance":
            summary = verify_provenance(
                args.evidence_dir,
                matrix=matrix,
                repo_root=args.repo_root,
                expected_digest=args.expected_digest,
                expected_release_identity_sha256=args.expected_release_identity_sha256,
            )
            print(json.dumps(summary, indent=2, sort_keys=True))
            return 0

        if args.command in ("apply", "check"):
            prov_map = _load_provenance_map(args.evidence_dir, matrix=matrix, repo_root=args.repo_root)
            apply_mode = args.command == "apply"
            if args.target in ("docker", "k8s"):
                raw_text = sys.stdin.read()
                docs = load_yaml_docs(raw_text, args.target, "overlay-schema")
                if args.target == "docker":
                    out_docs, verified = process_docker_compose(
                        docs, matrix=matrix, provenance_by_workload=prov_map, apply_mode=apply_mode
                    )
                else:
                    out_docs, verified = process_kubernetes_manifests(
                        docs, matrix=matrix, provenance_by_workload=prov_map, apply_mode=apply_mode
                    )
                if apply_mode:
                    _import_yaml().safe_dump_all(out_docs, sys.stdout, sort_keys=False)
                else:
                    print(json.dumps({"status": "valid", "target": args.target, "workloads": verified, "productionAuthorityGranted": False}, indent=2, sort_keys=True))
                return 0
            if args.target == "k8s-values":
                verified = check_helm_values(sys.stdin.read(), matrix=matrix, provenance_by_workload=prov_map)
                print(json.dumps({"status": "valid", "target": "k8s-values", "workloads": verified, "productionAuthorityGranted": False}, indent=2, sort_keys=True))
                return 0
            if args.target == "docker-env":
                verified = check_docker_env(sys.stdin.read(), matrix=matrix, provenance_by_workload=prov_map)
                print(json.dumps({"status": "valid", "target": "docker-env", "workloads": verified, "productionAuthorityGranted": False}, indent=2, sort_keys=True))
                return 0
            if args.target == "aca":
                require(args.params is not None and args.params.is_file(), "aca", "variable-missing", "--params file is required for check aca.")
                raw_params = args.params.read_text(encoding="utf-8")
                if args.params.suffix == ".json":
                    parsed = parse_strict_json_bytes(raw_params.encode("utf-8"), "aca", "overlay-schema")
                    require(isinstance(parsed, dict), "aca", "overlay-schema", "ACA JSON params must be an object.")
                    param_dict = parsed
                else:
                    param_dict = parse_bicepparam(raw_params)
                verified = check_aca_parameters(param_dict, matrix=matrix, provenance_by_workload=prov_map)
                print(json.dumps({"status": "valid", "target": "aca", "workloads": verified, "productionAuthorityGranted": False}, indent=2, sort_keys=True))
                return 0

        if args.command == "verify-runtime":
            prov_map = _load_provenance_map(args.evidence_dir, matrix=matrix, repo_root=args.repo_root)
            obs = parse_strict_json_bytes(args.observation.read_bytes(), "runtime-observation", "runtime-schema")
            summary = verify_runtime_conformance(obs, matrix=matrix, provenance_by_workload=prov_map)
            print(json.dumps(summary, indent=2, sort_keys=True))
            return 0

        if args.command == "rollback":
            prov = verify_provenance(args.target_evidence_dir, matrix=matrix, repo_root=args.repo_root)
            req = parse_strict_json_bytes(args.request.read_bytes(), "rollback", "rollback-schema")
            post_obs = None
            if args.post_rollout_observation is not None:
                post_obs = parse_strict_json_bytes(args.post_rollout_observation.read_bytes(), "runtime-observation", "runtime-schema")
            summary = validate_rollback(req, matrix=matrix, target_provenance=prov, post_rollout_observation=post_obs)
            print(json.dumps(summary, indent=2, sort_keys=True))
            return 0

    except ImagePolicyError as error:
        print(json.dumps({"status": "failed", "error": error.to_dict()}, indent=2, sort_keys=True), file=sys.stderr)
        return 1
    except OSError as error:
        print(json.dumps({"status": "failed", "error": {"resource": "cli", "evidenceCategory": "io-error", "message": sanitize_diagnostic(str(error))}}, indent=2, sort_keys=True), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
