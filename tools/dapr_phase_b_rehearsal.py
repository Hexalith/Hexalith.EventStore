"""Fail-closed, non-authorizing Story 3.21 Phase B rehearsal receipt verifier (stdlib only).

Validates incoming Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipts
(`hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`) offline using only EventStore's
own tracked files (`submodules: false` CI safe; zero runtime dependency on `references/`).
Never grants production, broker-selection, or AD-26 promotion authority.
"""

from __future__ import annotations

import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import re
import stat
from typing import Any
import unicodedata

SCHEMA = "hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1"
RESULT_SCHEMA = "hexalith.eventstore.dapr-phase-b-rehearsal-result.v1"

DEFAULT_PROFILE_RELPATH = "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json"
BUILDS_PUBLICATION_RELPATH = (
    "deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json"
)

MAX_BYTES = 1024 * 1024
MAX_DEPTH = 32

DAPR_MINIMUM_FLOOR = (1, 18, 3)

# Verbatim Attempt 2 (Run 46700491285) constants from Story 3.21 reconciliation.
ATTEMPT_2_PROFILE_ID = "kafka-only-1.19.2-v2"
ATTEMPT_2_RUN_ID = 46700491285
ATTEMPT_2_JOB_ID = 142832335572
ATTEMPT_2_TAG = "qualification/kafka-phase-a/attempt-2-f61055a6"
ATTEMPT_2_PLATFORM_COMMIT = "f61055a69cdbfa49bd6653d873256c7b22de1bca"
ATTEMPT_2_EVENTSTORE_COMMIT = "d118c1f86b53b1bc723fcecb7107335b993f5951"
ATTEMPT_2_PLATFORM_CONFIG_SHA256 = "f715a06e23a79d43f6819bf65d11a68703a03ea0ca75befcb9b99573d32b7fca"
ATTEMPT_2_ARTIFACT_ID = 15515797311
ATTEMPT_2_ARTIFACT_NAME = "platform-kafka-phase-a-46700491285-1"
ATTEMPT_2_ARTIFACT_ZIP_SHA256 = "a493bb4c1b1363b4ce6d1ca6fc200552ebb6ace656584db5fc9c822b9e6d29f8"
ATTEMPT_2_TECHNICAL_STDOUT_SHA256 = "e618bbfc7071fb917f28dc34ac2e004ac8ad4571c2e8d4114766ee894799c2de"
ATTEMPT_2_AUTHORITY_STDOUT_SHA256 = "a03a64c636f11983070c15c80f8e47c6ca725f5559cdd659b3ab41b389801163"
ATTEMPT_2_PASSED_VECTORS = 12
ATTEMPT_2_TOTAL_VECTORS = 12

# Verbatim Story 4.5 constants from Story 3.21 reconciliation & Code Map.
STORY_4_5_HELM_LOCK_PATH = "eng/helm-qualification/dapr-1.19.2.json"
STORY_4_5_HELM_LOCK_SHA256 = "4d245c228e0cab47e5f0df22bd1746daa83a0c8c79dbe802345dc26565981087"
STORY_4_5_HELM_RECORD_SHA256 = "a8a65dec91542830255ba2a650716b728e3b797295c1c3cd04b75d236aef8c3a"

# Verbatim Builds v6.12.2 constants from tools/tests/test_builds_pin_alignment.py.
BUILDS_VERSION = "6.12.2"
BUILDS_TAG = "v6.12.2"
BUILDS_COMMIT = "9ebef3185051adc0dc0c0393e9c33998f048d712"
BUILDS_PUBLICATION_SHA256 = "d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac"
BUILDS_ARTIFACT_RUN = 46589344222
BUILDS_ARTIFACT_ID = 15459042264
BUILDS_CLI_PACKAGE_ID = "Hexalith.Builds.Module.Cli"

# Story 4.16 Path C1 constants.
STORY_4_16_PATH = "path-c1"
STORY_4_16_EXCEPTION_ID = "postgresql-append-write-once-trigger"
STORY_4_16_ACTOR_STATE_TYPE = "state.postgresql"
STORY_4_16_ACTOR_STATE_VERSION = "v1"
STORY_4_16_ALLOWED_STATUSES = ("pending-separate-proof", "verified")

ALLOWED_ACTOR_STATE_BACKENDS = ("state.postgresql/v1",)

REQUIRED_RUNTIME_IMAGE_KEYS = (
    "daprd",
    "operator",
    "injector",
    "sentry",
    "placement",
    "scheduler",
    "kafka",
)

KUBERNETES_CHECKS = (
    "admissionAndSidecarInjection",
    "mtlsAndTrustDomain",
    "dnsAndNativeTls",
    "openBaoGrantsAndGenerations",
    "topicCatalogAndDlq",
    "durableStorageRestart",
    "schedulerAndPlacement",
    "isolatedRestore",
    "declarationDerivedSubscriptions",
)

PHASE_B_VECTORS = (
    "cold-cert-revocation",
    "at-least-once-delivery",
    "message-identity",
    "deduplication",
    "dead-letter-capture",
    "delivery-retention",
    "backlog-recovery",
)

RECEIPT_TOP_KEYS = (
    "schema",
    "schemaVersion",
    "purpose",
    "target",
    "executionStage",
    "productionEligible",
    "selectedBroker",
    "broker",
    "capturedAt",
    "rehearsal",
    "phaseA",
    "runtime",
    "builds",
    "story45",
    "story416",
    "kubernetesChecks",
    "vectors",
)

REHEARSAL_KEYS = (
    "clusterId",
    "namespace",
    "platformCommit",
    "eventStoreCommit",
    "composedWorkloadImage",
    "actorStateBackend",
    "openBao",
)

OPENBAO_KEYS = ("version", "image")

PHASE_A_KEYS = (
    "profileId",
    "profilePath",
    "profileSha256",
    "runId",
    "jobId",
    "tag",
    "platformCommit",
    "eventStoreCommit",
    "platformConfigSha256",
    "artifactId",
    "artifactName",
    "artifactZipSha256",
    "technicalStdoutSha256",
    "authorityStdoutSha256",
    "passedVectors",
    "totalVectors",
)

RUNTIME_KEYS = (
    "version",
    "minimum",
    "componentsVersion",
    "cliVersion",
    "sdkVersion",
    "kafkaVersion",
    "chart",
    "images",
)

CHART_KEYS = ("version", "appVersion", "sha256")

BUILDS_KEYS = (
    "version",
    "tag",
    "commit",
    "publicationPath",
    "publicationSha256",
    "artifactDigest",
    "cliArchiveSha256",
)

STORY_4_5_KEYS = (
    "helmLockPath",
    "helmLockSha256",
    "helmQualificationRecordSha256",
)

STORY_4_16_KEYS = (
    "path",
    "exceptionId",
    "actorStateType",
    "actorStateVersion",
    "runtimeVersion",
    "sdkVersion",
    "appendProtectionStatus",
    "triggerDigest",
)

CHECK_KEYS = ("result", "evidenceSha256")
COLD_CERT_VECTOR_KEYS = (
    "result",
    "evidenceSha256",
    "oldCertSha256",
    "newCertSha256",
    "oldCertRejected",
    "staleEffects",
)

SHA256_RE = re.compile(r"^[0-9a-f]{64}$")
SHA1_RE = re.compile(r"^[0-9a-f]{40}$")
ARTIFACT_DIGEST_RE = re.compile(r"^sha256:[0-9a-f]{64}$")
_OCI_SEGMENT = r"[a-z0-9]+(?:[._-][a-z0-9]+)*"
_REGISTRY_HOST = (
    r"(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?(?:\.[a-z0-9](?:[a-z0-9-]*[a-z0-9])?)+(?::[0-9]{1,5})?"
    r"|[a-z0-9](?:[a-z0-9-]*[a-z0-9])?:[0-9]{1,5})"
)
IMMUTABLE_IMAGE_RE = re.compile(
    rf"^(?:{_REGISTRY_HOST}/)?{_OCI_SEGMENT}(?:/{_OCI_SEGMENT})*@sha256:[0-9a-f]{{64}}$"
)
THREE_PART_VERSION_RE = re.compile(r"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$")
UTC_TIMESTAMP_RE = re.compile(r"^(\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2})(?:\.(\d{1,9}))?Z$")
K8S_NAMESPACE_RE = re.compile(r"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$")
SAFE_PATH_RE = re.compile(r"^[A-Za-z0-9_.@/-]+$")

RAW_PRIVATE_KEY_BYTES_RE = re.compile(
    rb"-----BEGIN [^-]*PRIVATE KEY-----|-----BEGIN PGP PRIVATE KEY BLOCK-----",
    re.IGNORECASE,
)

PRIVATE_KEY_TEXT_RE = re.compile(
    r"-----BEGIN [^-]*PRIVATE KEY-----|-----BEGIN PGP PRIVATE KEY BLOCK-----",
    re.IGNORECASE,
)

SECRET_VALUE_PATTERNS = (
    PRIVATE_KEY_TEXT_RE,
    re.compile(r"(?i)\bbearer\s+[A-Za-z0-9._~+/=-]{8,}"),
    re.compile(r"\b(?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{16,}\b"),
    re.compile(r"\bgithub_pat_[A-Za-z0-9_]{20,}\b"),
    re.compile(r"\bhv[sbr]\.[A-Za-z0-9_-]{10,}\b"),
    re.compile(r"\beyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b"),
    re.compile(
        r"(?i)\b(?:password|passwd|passphrase|secretvalue|secret_value|client_secret|clientsecret"
        r"|secret_key|secretkey|private_key|privatekey|api_key|apikey|access_token|accesstoken"
        r"|vault_token|vaulttoken|openbao_token|openbaotoken|auth_token|authtoken|token)\s*[:=]\s*\S+"
    ),
    re.compile(r"[a-zA-Z][a-zA-Z0-9+.-]*://[^/\s:@]*:[^/\s@]+@"),
)

FORBIDDEN_KEY_MARKERS = (
    "secretvalue",
    "password",
    "passwd",
    "passphrase",
    "privatekey",
    "clientsecret",
    "secretkey",
    "apikey",
    "accesstoken",
    "refreshtoken",
    "bearertoken",
    "vaulttoken",
    "openbaotoken",
    "authtoken",
    "sessiontoken",
    "idtoken",
    "authorization",
    "credential",
)

FORBIDDEN_EXACT_KEYS = frozenset({"secret", "token"})

PRODUCTION_REFUSAL_MESSAGE = (
    "production eligibility FAIL: Phase B rehearsal intake never issues production authority; "
    "adopted-AD-26 PR/CI/maintainer promotion, Story 4.16 Path C1 append/conflict-protection proof, "
    "Story 7.22 restore posture, and Story 5.7/3.19 publication/profile bindings remain separate gates"
)


class RehearsalValidationError(Exception):
    """Fail-closed structural, hygiene, pin, or boundary error (exit 2)."""

    def __init__(self, field: str, message: str) -> None:
        super().__init__(f"{field}: {message}")
        self.field = field
        self.message = message


def canonical_json(value: Any) -> str:
    """Serialize a value as deterministic canonical ASCII JSON with trailing newline."""
    return json.dumps(value, sort_keys=True, separators=(",", ":"), ensure_ascii=True, allow_nan=False) + "\n"


def _sha256_bytes(content: bytes) -> str:
    return hashlib.sha256(content).hexdigest()


def _is_strict_int(value: Any) -> bool:
    return type(value) is int


def _fail(field: str, message: str) -> None:
    raise RehearsalValidationError(field, message)


def _require(condition: bool, field: str, message: str) -> None:
    if not condition:
        raise RehearsalValidationError(field, message)


def _no_symbolic_ancestors(path: Path, field: str) -> Path:
    try:
        raw_str = os.fspath(path)
        _require(isinstance(raw_str, str) and "\x00" not in raw_str, field, "invalid file path")
        raw = Path(raw_str)
        _require(".." not in raw.parts, field, "path traversal ('..') is forbidden")
        candidate = raw.absolute()
        for part in (candidate, *candidate.parents):
            if part.is_symlink():
                _fail(field, "symlinked file or ancestor directory is forbidden")
    except RehearsalValidationError:
        raise
    except (OSError, ValueError):
        _fail(field, "invalid file path")
    return candidate


def _read_regular_file(path: Path, field: str, *, limit: int = MAX_BYTES) -> bytes:
    candidate = _no_symbolic_ancestors(path, field)
    flags = os.O_RDONLY | getattr(os, "O_NOFOLLOW", 0) | getattr(os, "O_NONBLOCK", 0)
    try:
        lstat_result = candidate.lstat()
    except (OSError, ValueError):
        _fail(field, "file not found or unreadable")
    _require(not stat.S_ISLNK(lstat_result.st_mode), field, "symlinked file is forbidden")
    _require(stat.S_ISREG(lstat_result.st_mode), field, "path must be a regular file")
    try:
        fd = os.open(candidate, flags)
    except (OSError, ValueError):
        _fail(field, "failed to open regular file safely")
    try:
        fstat_result = os.fstat(fd)
        _require(stat.S_ISREG(fstat_result.st_mode), field, "opened descriptor is not a regular file")
        with os.fdopen(fd, "rb") as handle:
            fd = -1
            content = handle.read(limit + 1)
    except RehearsalValidationError:
        raise
    except (OSError, ValueError):
        _fail(field, "failed to read file bytes")
    finally:
        if fd >= 0:
            os.close(fd)
    _require(len(content) > 0, field, "file is empty")
    _require(len(content) <= limit, field, f"file exceeds maximum size of {limit} bytes")
    return content


def _contains_secret_value(text: str) -> bool:
    return any(pattern.search(text) for pattern in SECRET_VALUE_PATTERNS)


def _is_forbidden_field_name(entry_name: str) -> bool:
    normalized = re.sub(r"[^a-z0-9]", "", entry_name.lower())
    if normalized in FORBIDDEN_EXACT_KEYS:
        return True
    if any(marker in normalized for marker in FORBIDDEN_KEY_MARKERS):
        return True
    return normalized.endswith(("secret", "token", "password", "privatekey"))


def _is_forbidden_entry(entry_name: str) -> bool:
    return _is_forbidden_field_name(entry_name) or _contains_secret_value(entry_name)


def _safe_field_label(entry_name: str) -> str:
    return "<redacted-key>" if _is_forbidden_entry(entry_name) else entry_name


def _check_depth(node: Any, field: str, level: int = 0) -> None:
    _require(level <= MAX_DEPTH, field, f"JSON nesting depth exceeds maximum of {MAX_DEPTH}")
    if isinstance(node, dict):
        for entry_name, value in node.items():
            safe_label = _safe_field_label(str(entry_name))
            child = f"{field}.{safe_label}" if field else safe_label
            _check_depth(value, child, level + 1)
    elif isinstance(node, list):
        for index, item in enumerate(node):
            _check_depth(item, f"{field}[{index}]", level + 1)


def scan_secret_hygiene(node: Any, path: str = "$") -> None:
    """Reject any secret-like key name or secret/private-key material with zero echo."""
    if isinstance(node, dict):
        for entry_name, value in node.items():
            name_str = str(entry_name)
            safe_label = _safe_field_label(name_str)
            child_path = safe_label if path == "$" else f"{path}.{safe_label}"
            if _is_forbidden_entry(name_str):
                _fail(child_path, "forbidden secret/credential key detected")
            scan_secret_hygiene(value, child_path)
    elif isinstance(node, list):
        for index, item in enumerate(node):
            scan_secret_hygiene(item, f"{path}[{index}]")
    elif isinstance(node, str):
        if _contains_secret_value(node):
            _fail(path, "forbidden private-key or secret material detected")


def parse_strict_json(content: bytes, field: str, *, scan_secrets: bool = True) -> dict[str, Any]:
    """Parse strict UTF-8 JSON object rejecting duplicate keys, NaN/Inf, depth > 32, and secrets."""
    if scan_secrets and RAW_PRIVATE_KEY_BYTES_RE.search(content):
        _fail(field, "forbidden private-key material detected")
    try:
        decoded = content.decode("utf-8")
    except UnicodeDecodeError:
        _fail(field, "invalid UTF-8 encoding")

    def unique_pairs(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
        result: dict[str, Any] = {}
        for entry_name, value in pairs:
            if entry_name in result:
                _fail(field, f"duplicate JSON key '{_safe_field_label(entry_name)}'")
            result[entry_name] = value
        return result

    def reject_constant(_token: str) -> Any:
        _fail(field, "non-standard JSON numeric constant (NaN/Infinity) is forbidden")

    try:
        parsed = json.loads(decoded, object_pairs_hook=unique_pairs, parse_constant=reject_constant)
    except RehearsalValidationError:
        raise
    except (ValueError, RecursionError):
        _fail(field, "malformed JSON document")

    _check_depth(parsed, field, 0)
    _require(isinstance(parsed, dict), field, "expected top-level JSON object")
    if scan_secrets:
        scan_secret_hygiene(parsed, "$")
    return parsed


def load_json_file(
    path: Path,
    field: str = "receipt",
    *,
    limit: int = MAX_BYTES,
    scan_secrets: bool = True,
) -> tuple[bytes, dict[str, Any]]:
    """Safely read and strictly parse a regular non-symlink JSON file."""
    content = _read_regular_file(path, field, limit=limit)
    parsed = parse_strict_json(content, field, scan_secrets=scan_secrets)
    return content, parsed


def parse_three_part_version(value: Any, field: str) -> tuple[int, int, int]:
    """Parse a strict three-part semantic version string (major.minor.patch)."""
    _require(isinstance(value, str), field, "expected three-part version string")
    match = THREE_PART_VERSION_RE.fullmatch(value)
    _require(match is not None, field, "invalid three-part version string")
    return int(match.group(1)), int(match.group(2)), int(match.group(3))


def meets_openbao_floor(version: tuple[int, int, int]) -> bool:
    """Mirror ProductionProfileValidator.MeetsOpenBaoFloor (>= 2.7.1, or 2.6.x >= 2.6.4)."""
    major, minor, patch = version
    return version >= (2, 7, 1) or (major == 2 and minor == 6 and patch >= 4)


def _require_closed_dict(value: Any, keys: tuple[str, ...], field: str) -> dict[str, Any]:
    _require(isinstance(value, dict), field, "expected JSON object")
    expected = set(keys)
    actual = set(value.keys())
    unknown = sorted(actual - expected)
    if unknown:
        first_unknown = _safe_field_label(str(unknown[0]))
        unknown_path = first_unknown if field == "$" else f"{field}.{first_unknown}"
        _fail(unknown_path, "unknown key is forbidden in closed schema")
    missing = sorted(expected - actual)
    if missing:
        first_missing = missing[0]
        missing_path = first_missing if field == "$" else f"{field}.{first_missing}"
        _fail(missing_path, "missing required key")
    return value


def _require_text(value: Any, field: str, *, max_len: int = 256) -> str:
    _require(
        isinstance(value, str)
        and 0 < len(value) <= max_len
        and value == value.strip()
        and len(value.strip()) > 0
        and all(unicodedata.category(ch) not in ("Cc", "Cf") for ch in value),
        field,
        "expected non-empty trimmed printable string without control or format characters",
    )
    return value


def _require_safe_relpath(value: Any, field: str) -> str:
    text = _require_text(value, field)
    _require(
        SAFE_PATH_RE.fullmatch(text) is not None
        and not text.startswith("/")
        and all(part not in ("", ".", "..") for part in text.split("/")),
        field,
        "expected safe relative path",
    )
    return text


def _require_sha256(value: Any, field: str) -> str:
    _require(isinstance(value, str) and SHA256_RE.fullmatch(value) is not None, field, "expected 64-hex SHA-256 digest")
    return value


def _require_sha1(value: Any, field: str) -> str:
    _require(isinstance(value, str) and SHA1_RE.fullmatch(value) is not None, field, "expected 40-hex Git commit SHA")
    return value


def _extract_image_digest(ref: str) -> str:
    return ref.rsplit("@sha256:", 1)[1]


def _require_immutable_image(value: Any, field: str) -> str:
    _require(
        isinstance(value, str) and IMMUTABLE_IMAGE_RE.fullmatch(value) is not None,
        field,
        "expected immutable digest-pinned image reference (repository@sha256:<64-hex>; mutable :tag forbidden)",
    )
    prefix = value.split("@sha256:", 1)[0]
    first_segment = prefix.split("/", 1)[0]
    if ":" in first_segment:
        port_text = first_segment.rsplit(":", 1)[1]
        port = int(port_text)
        _require(1 <= port <= 65535, field, "registry port must be between 1 and 65535")
    return value


def _require_timestamp(value: Any, field: str) -> dt.datetime:
    _require(
        isinstance(value, str),
        field,
        "expected UTC ISO-8601 timestamp (YYYY-MM-DDTHH:MM:SS[.fffffffff]Z)",
    )
    match = UTC_TIMESTAMP_RE.fullmatch(value)
    _require(
        match is not None,
        field,
        "expected UTC ISO-8601 timestamp (YYYY-MM-DDTHH:MM:SS[.fffffffff]Z)",
    )
    try:
        base = dt.datetime.strptime(match.group(1), "%Y-%m-%dT%H:%M:%S").replace(tzinfo=dt.timezone.utc)
    except ValueError:
        _fail(field, "invalid UTC calendar timestamp")
        raise AssertionError("unreachable")
    frac = match.group(2)
    if frac:
        micros = int(frac[:6].ljust(6, "0"))
        return base.replace(microsecond=micros)
    return base


def load_trusted_baseline(
    profile_path: Path | None = None,
    *,
    repo_root: Path | None = None,
) -> dict[str, Any]:
    """Load dynamic runtime, chart, image, v2 lock, and Builds v6.12.2 baselines from EventStore's tracked files."""
    root = Path(repo_root) if repo_root is not None else Path(__file__).resolve().parents[1]
    default_profile_path = root / DEFAULT_PROFILE_RELPATH
    default_lock_bytes = _read_regular_file(default_profile_path, "profile")
    default_lock_sha256 = _sha256_bytes(default_lock_bytes)

    resolved_profile = Path(profile_path) if profile_path is not None else default_profile_path
    lock_bytes, lock_data = load_json_file(resolved_profile, "profile", scan_secrets=False)
    lock_sha256 = _sha256_bytes(lock_bytes)
    _require(
        lock_sha256 == default_lock_sha256,
        "profile",
        "custom --profile digest does not match EventStore's tracked v2 lock",
    )

    _require(
        lock_data.get("profileId") == ATTEMPT_2_PROFILE_ID,
        "profile.profileId",
        f"expected '{ATTEMPT_2_PROFILE_ID}'",
    )
    _require(lock_data.get("brokers") == ["kafka"], "profile.brokers", "expected Kafka-only profile ['kafka']")
    _require(
        _is_strict_int(lock_data.get("diagnosticVersion")) and lock_data.get("diagnosticVersion") == 3,
        "profile.diagnosticVersion",
        "expected diagnosticVersion 3",
    )
    _require(lock_data.get("productionEligible") is False, "profile.productionEligible", "expected false")
    _require(lock_data.get("selectedBroker") is None, "profile.selectedBroker", "expected null")

    runtime = lock_data.get("runtime")
    _require(isinstance(runtime, dict), "profile.runtime", "expected object")
    runtime_version_str = runtime.get("version")
    runtime_version = parse_three_part_version(runtime_version_str, "profile.runtime.version")
    _require(runtime_version >= DAPR_MINIMUM_FLOOR, "profile.runtime.version", "Dapr runtime below 1.18.3 floor")

    minimum_version_str = runtime.get("minimum")
    minimum_version = parse_three_part_version(minimum_version_str, "profile.runtime.minimum")
    _require(minimum_version >= DAPR_MINIMUM_FLOOR, "profile.runtime.minimum", "Dapr minimum below 1.18.3 floor")
    _require(
        runtime_version >= minimum_version,
        "profile.runtime.version",
        "Dapr runtime version is below declared minimum floor",
    )

    components_version_str = runtime.get("componentsVersion")
    parse_three_part_version(components_version_str, "profile.runtime.componentsVersion")
    cli_version_str = runtime.get("cliVersion")
    parse_three_part_version(cli_version_str, "profile.runtime.cliVersion")

    sdk = lock_data.get("sdk")
    _require(isinstance(sdk, dict), "profile.sdk", "expected object")
    sdk_version_str = sdk.get("version")
    parse_three_part_version(sdk_version_str, "profile.sdk.version")

    chart = lock_data.get("chart")
    _require(isinstance(chart, dict), "profile.chart", "expected object")
    chart_version = chart.get("version")
    chart_app_version = chart.get("appVersion")
    chart_sha256 = _require_sha256(chart.get("sha256"), "profile.chart.sha256")
    parse_three_part_version(chart_version, "profile.chart.version")
    parse_three_part_version(chart_app_version, "profile.chart.appVersion")
    _require(
        chart_app_version == runtime_version_str,
        "profile.chart.appVersion",
        "Dapr Helm chart appVersion does not match runtime.version",
    )

    images_obj = lock_data.get("images")
    _require(isinstance(images_obj, dict), "profile.images", "expected object")
    locked_images: dict[str, str] = {}
    for image_name in REQUIRED_RUNTIME_IMAGE_KEYS:
        entry = images_obj.get(image_name)
        _require(isinstance(entry, dict), f"profile.images.{image_name}", "expected object")
        ref = _require_immutable_image(
            entry.get("reference"),
            f"profile.images.{image_name}.reference",
        )
        manifest = entry.get("manifest")
        _require(isinstance(manifest, dict), f"profile.images.{image_name}.manifest", "expected object")
        manifest_sha = _require_sha256(manifest.get("sha256"), f"profile.images.{image_name}.manifest.sha256")
        _require(
            _extract_image_digest(ref) == manifest_sha,
            f"profile.images.{image_name}.manifest.sha256",
            "image manifest sha256 does not match reference digest",
        )
        locked_images[image_name] = ref
    kafka_version_str = images_obj["kafka"].get("version")
    parse_three_part_version(kafka_version_str, "profile.images.kafka.version")

    openbao_lock = lock_data.get("openbao")
    _require(isinstance(openbao_lock, dict), "profile.openbao", "expected object")
    phase_a_openbao_digests: set[str] = set()
    openbao_lock_ref = _require_immutable_image(openbao_lock.get("reference"), "profile.openbao.reference")
    phase_a_openbao_digests.add(_extract_image_digest(openbao_lock_ref))
    openbao_manifest = openbao_lock.get("manifest")
    _require(isinstance(openbao_manifest, dict), "profile.openbao.manifest", "expected object")
    openbao_manifest_sha = _require_sha256(openbao_manifest.get("sha256"), "profile.openbao.manifest.sha256")
    _require(
        _extract_image_digest(openbao_lock_ref) == openbao_manifest_sha,
        "profile.openbao.manifest.sha256",
        "openbao manifest sha256 does not match reference digest",
    )
    phase_a_openbao_digests.add(openbao_manifest_sha)
    openbao_children = openbao_lock.get("children")
    _require(isinstance(openbao_children, dict), "profile.openbao.children", "expected object")
    for arch in ("amd64", "arm64"):
        child = openbao_children.get(arch)
        _require(isinstance(child, dict), f"profile.openbao.children.{arch}", "expected object")
        child_digest = child.get("digest")
        _require(
            isinstance(child_digest, str) and ARTIFACT_DIGEST_RE.fullmatch(child_digest) is not None,
            f"profile.openbao.children.{arch}.digest",
            "expected sha256:<64-hex>",
        )
        phase_a_openbao_digests.add(child_digest.split("sha256:", 1)[1])

    pub_path = root / BUILDS_PUBLICATION_RELPATH
    pub_bytes, pub_data = load_json_file(pub_path, "buildsPublication", scan_secrets=False)
    pub_sha256 = _sha256_bytes(pub_bytes)
    _require(
        pub_sha256 == BUILDS_PUBLICATION_SHA256,
        "buildsPublication.sha256",
        "tracked Builds v6.12.2 publication manifest SHA-256 mismatch",
    )
    _require(
        pub_data.get("schema") == "hexalith.package-publication.v1",
        "buildsPublication.schema",
        "expected 'hexalith.package-publication.v1'",
    )
    _require(
        pub_data.get("repository") == "Hexalith/Hexalith.Builds",
        "buildsPublication.repository",
        "expected 'Hexalith/Hexalith.Builds'",
    )
    _require(pub_data.get("version") == BUILDS_VERSION, "buildsPublication.version", f"expected '{BUILDS_VERSION}'")
    _require(pub_data.get("sha") == BUILDS_COMMIT, "buildsPublication.sha", f"expected '{BUILDS_COMMIT}'")
    _require(
        _is_strict_int(pub_data.get("artifactRun")) and pub_data.get("artifactRun") == BUILDS_ARTIFACT_RUN,
        "buildsPublication.artifactRun",
        f"expected {BUILDS_ARTIFACT_RUN}",
    )
    _require(
        _is_strict_int(pub_data.get("artifactId")) and pub_data.get("artifactId") == BUILDS_ARTIFACT_ID,
        "buildsPublication.artifactId",
        f"expected {BUILDS_ARTIFACT_ID}",
    )
    artifact_digest = pub_data.get("artifactDigest")
    _require(
        isinstance(artifact_digest, str) and ARTIFACT_DIGEST_RE.fullmatch(artifact_digest) is not None,
        "buildsPublication.artifactDigest",
        "expected sha256:<64-hex>",
    )
    packages = pub_data.get("packages")
    _require(isinstance(packages, list), "buildsPublication.packages", "expected list")
    cli_entries = [
        entry
        for entry in packages
        if isinstance(entry, dict) and entry.get("id") == BUILDS_CLI_PACKAGE_ID
    ]
    _require(len(cli_entries) == 1, "buildsPublication.packages", f"expected single {BUILDS_CLI_PACKAGE_ID} entry")
    cli_archive_sha256 = _require_sha256(
        cli_entries[0].get("archiveSha256"),
        f"buildsPublication.packages[{BUILDS_CLI_PACKAGE_ID}].archiveSha256",
    )

    return {
        "profileId": ATTEMPT_2_PROFILE_ID,
        "profilePath": DEFAULT_PROFILE_RELPATH,
        "profileSha256": lock_sha256,
        "runtimeVersion": runtime_version_str,
        "minimumRuntimeVersion": minimum_version_str,
        "componentsVersion": components_version_str,
        "cliVersion": cli_version_str,
        "sdkVersion": sdk_version_str,
        "kafkaVersion": kafka_version_str,
        "chart": {
            "version": chart_version,
            "appVersion": chart_app_version,
            "sha256": chart_sha256,
        },
        "images": locked_images,
        "phaseAOpenBaoDigests": frozenset(phase_a_openbao_digests),
        "builds": {
            "version": BUILDS_VERSION,
            "tag": BUILDS_TAG,
            "commit": BUILDS_COMMIT,
            "publicationPath": BUILDS_PUBLICATION_RELPATH,
            "publicationSha256": pub_sha256,
            "artifactDigest": artifact_digest,
            "cliArchiveSha256": cli_archive_sha256,
        },
    }


def _validate_receipt_structure_and_baseline(
    receipt: dict[str, Any],
    baseline: dict[str, Any],
) -> tuple[list[str], list[str]]:
    _require_closed_dict(receipt, RECEIPT_TOP_KEYS, "$")

    _require(receipt["schema"] == SCHEMA, "schema", f"expected '{SCHEMA}'")
    _require(
        _is_strict_int(receipt["schemaVersion"]) and receipt["schemaVersion"] == 1,
        "schemaVersion",
        "expected integer 1",
    )
    _require(
        receipt["purpose"] == "non-authorizing-phase-b-kubernetes-rehearsal",
        "purpose",
        "expected 'non-authorizing-phase-b-kubernetes-rehearsal'",
    )
    _require(
        receipt["target"] == "self-hosted-kubernetes",
        "target",
        "expected 'self-hosted-kubernetes'",
    )
    _require(
        receipt["executionStage"] == "phase-b-staging-kubernetes-rehearsal",
        "executionStage",
        "expected 'phase-b-staging-kubernetes-rehearsal'",
    )
    _require(
        receipt["productionEligible"] is False,
        "productionEligible",
        "must be false; Phase B rehearsal receipts never assert production eligibility",
    )
    _require(
        receipt["selectedBroker"] is None,
        "selectedBroker",
        "must be null; Phase B rehearsal receipts never select a production broker",
    )
    _require(
        receipt["broker"] == "kafka",
        "broker",
        "only 'kafka' is admitted; non-Kafka brokers are rejected",
    )
    _require_timestamp(receipt["capturedAt"], "capturedAt")

    # Rehearsal environment & OpenBao floor & non-SQLite actor state backend.
    rehearsal = _require_closed_dict(receipt["rehearsal"], REHEARSAL_KEYS, "rehearsal")
    _require_text(rehearsal["clusterId"], "rehearsal.clusterId")
    namespace = _require_text(rehearsal["namespace"], "rehearsal.namespace")
    _require(
        K8S_NAMESPACE_RE.fullmatch(namespace) is not None,
        "rehearsal.namespace",
        "expected valid Kubernetes RFC 1123 DNS label (lowercase alphanumeric and '-', max 63 chars)",
    )
    _require_sha1(rehearsal["platformCommit"], "rehearsal.platformCommit")
    _require_sha1(rehearsal["eventStoreCommit"], "rehearsal.eventStoreCommit")
    workload_image = _require_immutable_image(rehearsal["composedWorkloadImage"], "rehearsal.composedWorkloadImage")

    actor_backend = _require_text(rehearsal["actorStateBackend"], "rehearsal.actorStateBackend")
    if "sqlite" in actor_backend.lower():
        _fail("rehearsal.actorStateBackend", "SQLite actor readback is prohibited in Phase B Kubernetes rehearsal")
    _require(
        actor_backend in ALLOWED_ACTOR_STATE_BACKENDS,
        "rehearsal.actorStateBackend",
        f"expected one of {ALLOWED_ACTOR_STATE_BACKENDS}",
    )

    openbao = _require_closed_dict(rehearsal["openBao"], OPENBAO_KEYS, "rehearsal.openBao")
    openbao_version = parse_three_part_version(openbao["version"], "rehearsal.openBao.version")
    _require(
        meets_openbao_floor(openbao_version),
        "rehearsal.openBao.version",
        "OpenBao version is below ProductionProfileV2 floor (>= 2.7.1, or 2.6.x >= 2.6.4)",
    )
    openbao_image = _require_immutable_image(openbao["image"], "rehearsal.openBao.image")
    openbao_digest = _extract_image_digest(openbao_image)
    _require(
        openbao_digest not in baseline["phaseAOpenBaoDigests"],
        "rehearsal.openBao.image",
        "rehearsal OpenBao image must not reuse Phase A OpenBao 2.6.2 digest",
    )
    locked_runtime_digests = {_extract_image_digest(ref) for ref in baseline["images"].values()}
    _require(
        openbao_digest not in locked_runtime_digests,
        "rehearsal.openBao.image",
        "rehearsal OpenBao image must not reuse a pinned Dapr or Kafka image digest",
    )
    _require(
        openbao_digest != _extract_image_digest(workload_image),
        "rehearsal.openBao.image",
        "rehearsal OpenBao image must not reuse rehearsal.composedWorkloadImage digest",
    )

    # Phase A Attempt 2 (Run 46700491285) binding.
    phase_a = _require_closed_dict(receipt["phaseA"], PHASE_A_KEYS, "phaseA")
    _require(phase_a["profileId"] == baseline["profileId"], "phaseA.profileId", f"expected '{baseline['profileId']}'")
    _require_safe_relpath(phase_a["profilePath"], "phaseA.profilePath")
    _require(phase_a["profilePath"] == baseline["profilePath"], "phaseA.profilePath", f"expected '{baseline['profilePath']}'")
    _require_sha256(phase_a["profileSha256"], "phaseA.profileSha256")
    _require(
        phase_a["profileSha256"] == baseline["profileSha256"],
        "phaseA.profileSha256",
        "Phase A v2 lock digest mismatch",
    )
    _require(
        _is_strict_int(phase_a["runId"]) and phase_a["runId"] == ATTEMPT_2_RUN_ID,
        "phaseA.runId",
        f"expected Attempt 2 runId {ATTEMPT_2_RUN_ID}",
    )
    _require(
        _is_strict_int(phase_a["jobId"]) and phase_a["jobId"] == ATTEMPT_2_JOB_ID,
        "phaseA.jobId",
        f"expected Attempt 2 jobId {ATTEMPT_2_JOB_ID}",
    )
    _require(phase_a["tag"] == ATTEMPT_2_TAG, "phaseA.tag", f"expected '{ATTEMPT_2_TAG}'")
    _require_sha1(phase_a["platformCommit"], "phaseA.platformCommit")
    _require(
        phase_a["platformCommit"] == ATTEMPT_2_PLATFORM_COMMIT,
        "phaseA.platformCommit",
        "Attempt 2 Platform commit mismatch",
    )
    _require_sha1(phase_a["eventStoreCommit"], "phaseA.eventStoreCommit")
    _require(
        phase_a["eventStoreCommit"] == ATTEMPT_2_EVENTSTORE_COMMIT,
        "phaseA.eventStoreCommit",
        "Attempt 2 EventStore commit mismatch",
    )
    _require_sha256(phase_a["platformConfigSha256"], "phaseA.platformConfigSha256")
    _require(
        phase_a["platformConfigSha256"] == ATTEMPT_2_PLATFORM_CONFIG_SHA256,
        "phaseA.platformConfigSha256",
        "Attempt 2 Platform config SHA-256 mismatch",
    )
    _require(
        _is_strict_int(phase_a["artifactId"]) and phase_a["artifactId"] == ATTEMPT_2_ARTIFACT_ID,
        "phaseA.artifactId",
        f"expected Attempt 2 artifactId {ATTEMPT_2_ARTIFACT_ID}",
    )
    _require(
        phase_a["artifactName"] == ATTEMPT_2_ARTIFACT_NAME,
        "phaseA.artifactName",
        f"expected '{ATTEMPT_2_ARTIFACT_NAME}'",
    )
    _require_sha256(phase_a["artifactZipSha256"], "phaseA.artifactZipSha256")
    _require(
        phase_a["artifactZipSha256"] == ATTEMPT_2_ARTIFACT_ZIP_SHA256,
        "phaseA.artifactZipSha256",
        "Attempt 2 artifact ZIP SHA-256 mismatch",
    )
    _require_sha256(phase_a["technicalStdoutSha256"], "phaseA.technicalStdoutSha256")
    _require(
        phase_a["technicalStdoutSha256"] == ATTEMPT_2_TECHNICAL_STDOUT_SHA256,
        "phaseA.technicalStdoutSha256",
        "Attempt 2 technical stdout SHA-256 mismatch",
    )
    _require_sha256(phase_a["authorityStdoutSha256"], "phaseA.authorityStdoutSha256")
    _require(
        phase_a["authorityStdoutSha256"] == ATTEMPT_2_AUTHORITY_STDOUT_SHA256,
        "phaseA.authorityStdoutSha256",
        "Attempt 2 authority stdout SHA-256 mismatch",
    )
    _require(
        _is_strict_int(phase_a["passedVectors"]) and phase_a["passedVectors"] == ATTEMPT_2_PASSED_VECTORS,
        "phaseA.passedVectors",
        f"expected {ATTEMPT_2_PASSED_VECTORS}",
    )
    _require(
        _is_strict_int(phase_a["totalVectors"]) and phase_a["totalVectors"] == ATTEMPT_2_TOTAL_VECTORS,
        "phaseA.totalVectors",
        f"expected {ATTEMPT_2_TOTAL_VECTORS}",
    )

    # Runtime, chart, and immutable image digests bound dynamically to v2 lock.
    runtime = _require_closed_dict(receipt["runtime"], RUNTIME_KEYS, "runtime")
    dapr_version = parse_three_part_version(runtime["version"], "runtime.version")
    _require(
        dapr_version >= DAPR_MINIMUM_FLOOR,
        "runtime.version",
        "Dapr runtime version is below 1.18.3 floor",
    )
    _require(
        runtime["version"] == baseline["runtimeVersion"],
        "runtime.version",
        f"expected '{baseline['runtimeVersion']}' from v2 lock",
    )
    min_version = parse_three_part_version(runtime["minimum"], "runtime.minimum")
    _require(
        min_version >= DAPR_MINIMUM_FLOOR,
        "runtime.minimum",
        "Dapr minimum floor cannot be below 1.18.3",
    )
    _require(
        runtime["minimum"] == baseline["minimumRuntimeVersion"],
        "runtime.minimum",
        f"expected '{baseline['minimumRuntimeVersion']}' from v2 lock",
    )
    _require(
        runtime["componentsVersion"] == baseline["componentsVersion"],
        "runtime.componentsVersion",
        f"expected '{baseline['componentsVersion']}' from v2 lock",
    )
    _require(
        runtime["cliVersion"] == baseline["cliVersion"],
        "runtime.cliVersion",
        f"expected '{baseline['cliVersion']}' from v2 lock",
    )
    _require(
        runtime["sdkVersion"] == baseline["sdkVersion"],
        "runtime.sdkVersion",
        f"expected '{baseline['sdkVersion']}' from v2 lock",
    )
    _require(
        runtime["kafkaVersion"] == baseline["kafkaVersion"],
        "runtime.kafkaVersion",
        f"expected '{baseline['kafkaVersion']}' from v2 lock",
    )

    chart = _require_closed_dict(runtime["chart"], CHART_KEYS, "runtime.chart")
    _require(
        chart["version"] == baseline["chart"]["version"],
        "runtime.chart.version",
        f"expected '{baseline['chart']['version']}' from v2 lock",
    )
    _require(
        chart["appVersion"] == baseline["chart"]["appVersion"],
        "runtime.chart.appVersion",
        f"expected '{baseline['chart']['appVersion']}' from v2 lock",
    )
    _require_sha256(chart["sha256"], "runtime.chart.sha256")
    _require(
        chart["sha256"] == baseline["chart"]["sha256"],
        "runtime.chart.sha256",
        "Dapr Helm chart SHA-256 mismatch against v2 lock",
    )

    images = _require_closed_dict(runtime["images"], REQUIRED_RUNTIME_IMAGE_KEYS, "runtime.images")
    for image_name in REQUIRED_RUNTIME_IMAGE_KEYS:
        field_name = f"runtime.images.{image_name}"
        ref = _require_immutable_image(images[image_name], field_name)
        _require(
            ref == baseline["images"][image_name],
            field_name,
            "image digest mismatch against v2 lock",
        )

    # Builds v6.12.2 pin & dynamically loaded publication digest.
    builds = _require_closed_dict(receipt["builds"], BUILDS_KEYS, "builds")
    expected_builds = baseline["builds"]
    _require(builds["version"] == expected_builds["version"], "builds.version", f"expected '{expected_builds['version']}'")
    _require(builds["tag"] == expected_builds["tag"], "builds.tag", f"expected '{expected_builds['tag']}'")
    _require_sha1(builds["commit"], "builds.commit")
    _require(builds["commit"] == expected_builds["commit"], "builds.commit", "Builds v6.12.2 commit mismatch")
    _require_safe_relpath(builds["publicationPath"], "builds.publicationPath")
    _require(
        builds["publicationPath"] == expected_builds["publicationPath"],
        "builds.publicationPath",
        f"expected '{expected_builds['publicationPath']}'",
    )
    _require_sha256(builds["publicationSha256"], "builds.publicationSha256")
    _require(
        builds["publicationSha256"] == expected_builds["publicationSha256"],
        "builds.publicationSha256",
        "Builds v6.12.2 publication manifest SHA-256 mismatch",
    )
    _require(
        builds["artifactDigest"] == expected_builds["artifactDigest"],
        "builds.artifactDigest",
        "Builds v6.12.2 artifactDigest mismatch",
    )
    _require_sha256(builds["cliArchiveSha256"], "builds.cliArchiveSha256")
    _require(
        builds["cliArchiveSha256"] == expected_builds["cliArchiveSha256"],
        "builds.cliArchiveSha256",
        "Builds v6.12.2 CLI archive SHA-256 mismatch",
    )

    # Story 4.5 Helm lock and qualification record binding.
    story45 = _require_closed_dict(receipt["story45"], STORY_4_5_KEYS, "story45")
    _require_safe_relpath(story45["helmLockPath"], "story45.helmLockPath")
    _require(
        story45["helmLockPath"] == STORY_4_5_HELM_LOCK_PATH,
        "story45.helmLockPath",
        f"expected '{STORY_4_5_HELM_LOCK_PATH}'",
    )
    _require_sha256(story45["helmLockSha256"], "story45.helmLockSha256")
    _require(
        story45["helmLockSha256"] == STORY_4_5_HELM_LOCK_SHA256,
        "story45.helmLockSha256",
        "Story 4.5 dapr-1.19.2.json SHA-256 mismatch",
    )
    _require_sha256(story45["helmQualificationRecordSha256"], "story45.helmQualificationRecordSha256")
    _require(
        story45["helmQualificationRecordSha256"] == STORY_4_5_HELM_RECORD_SHA256,
        "story45.helmQualificationRecordSha256",
        "Story 4.5 Helm qualification record SHA-256 mismatch",
    )

    # Story 4.16 Path C1 pin binding.
    story416 = _require_closed_dict(receipt["story416"], STORY_4_16_KEYS, "story416")
    _require(story416["path"] == STORY_4_16_PATH, "story416.path", f"expected '{STORY_4_16_PATH}'")
    _require(
        story416["exceptionId"] == STORY_4_16_EXCEPTION_ID,
        "story416.exceptionId",
        f"expected '{STORY_4_16_EXCEPTION_ID}'",
    )
    _require(
        story416["actorStateType"] == STORY_4_16_ACTOR_STATE_TYPE,
        "story416.actorStateType",
        f"expected '{STORY_4_16_ACTOR_STATE_TYPE}'",
    )
    _require(
        story416["actorStateVersion"] == STORY_4_16_ACTOR_STATE_VERSION,
        "story416.actorStateVersion",
        f"expected '{STORY_4_16_ACTOR_STATE_VERSION}'",
    )
    _require(
        story416["runtimeVersion"] == baseline["runtimeVersion"],
        "story416.runtimeVersion",
        f"expected '{baseline['runtimeVersion']}' from v2 lock",
    )
    _require(
        story416["sdkVersion"] == baseline["sdkVersion"],
        "story416.sdkVersion",
        f"expected '{baseline['sdkVersion']}' from v2 lock",
    )
    status_416 = story416["appendProtectionStatus"]
    _require(
        status_416 in STORY_4_16_ALLOWED_STATUSES,
        "story416.appendProtectionStatus",
        f"expected one of {STORY_4_16_ALLOWED_STATUSES}",
    )
    if status_416 == "pending-separate-proof":
        _require(
            story416["triggerDigest"] is None,
            "story416.triggerDigest",
            "must be null when appendProtectionStatus is 'pending-separate-proof'",
        )
    else:
        _require_sha256(story416["triggerDigest"], "story416.triggerDigest")

    # 9 Kubernetes checks.
    k8s_checks = _require_closed_dict(receipt["kubernetesChecks"], KUBERNETES_CHECKS, "kubernetesChecks")
    failed_checks: list[str] = []
    for check_name in KUBERNETES_CHECKS:
        check_path = f"kubernetesChecks.{check_name}"
        entry = _require_closed_dict(k8s_checks[check_name], CHECK_KEYS, check_path)
        _require(entry["result"] in ("PASS", "FAIL"), f"{check_path}.result", "expected 'PASS' or 'FAIL'")
        _require_sha256(entry["evidenceSha256"], f"{check_path}.evidenceSha256")
        if entry["result"] != "PASS":
            failed_checks.append(check_name)

    # 7 Phase B vectors (with strict cold-cert-revocation predicate).
    vectors = _require_closed_dict(receipt["vectors"], PHASE_B_VECTORS, "vectors")
    failed_vectors: list[str] = []
    for vector_name in PHASE_B_VECTORS:
        vec_path = f"vectors.{vector_name}"
        if vector_name == "cold-cert-revocation":
            entry = _require_closed_dict(vectors[vector_name], COLD_CERT_VECTOR_KEYS, vec_path)
            _require(entry["result"] in ("PASS", "FAIL"), f"{vec_path}.result", "expected 'PASS' or 'FAIL'")
            _require_sha256(entry["evidenceSha256"], f"{vec_path}.evidenceSha256")
            old_cert = _require_sha256(entry["oldCertSha256"], f"{vec_path}.oldCertSha256")
            new_cert = _require_sha256(entry["newCertSha256"], f"{vec_path}.newCertSha256")
            _require(
                old_cert != new_cert,
                f"{vec_path}.newCertSha256",
                "cold-cert-revocation requires distinct oldCertSha256 and newCertSha256",
            )
            _require(type(entry["oldCertRejected"]) is bool, f"{vec_path}.oldCertRejected", "expected boolean")
            _require(
                _is_strict_int(entry["staleEffects"]) and entry["staleEffects"] >= 0,
                f"{vec_path}.staleEffects",
                "expected non-negative integer",
            )
            passed = (
                entry["result"] == "PASS"
                and entry["oldCertRejected"] is True
                and entry["staleEffects"] == 0
            )
            if not passed:
                failed_vectors.append(vector_name)
        else:
            entry = _require_closed_dict(vectors[vector_name], CHECK_KEYS, vec_path)
            _require(entry["result"] in ("PASS", "FAIL"), f"{vec_path}.result", "expected 'PASS' or 'FAIL'")
            _require_sha256(entry["evidenceSha256"], f"{vec_path}.evidenceSha256")
            if entry["result"] != "PASS":
                failed_vectors.append(vector_name)

    return failed_checks, failed_vectors


def validate_rehearsal_receipt(
    receipt_path: Path,
    *,
    profile_path: Path | None = None,
    allow_failures: bool = False,
    require_production_authority: bool = False,
    repo_root: Path | None = None,
) -> tuple[dict[str, Any], int]:
    """Validate a Phase B rehearsal receipt and return `(result_payload, exit_code)`."""
    try:
        baseline = load_trusted_baseline(profile_path=profile_path, repo_root=repo_root)
        receipt_bytes, receipt = load_json_file(Path(receipt_path), "receipt", scan_secrets=True)
        receipt_sha256 = _sha256_bytes(receipt_bytes)
        failed_checks, failed_vectors = _validate_receipt_structure_and_baseline(receipt, baseline)
    except RehearsalValidationError as error:
        return (
            {
                "schema": RESULT_SCHEMA,
                "integrity": "FAIL",
                "technicalQualification": "UNEVALUATED",
                "productionEligibility": "FAIL",
                "selectedBroker": None,
                "field": error.field,
                "error": f"{error.field}: {error.message}",
                "failedChecks": [],
                "failedVectors": [],
            },
            2,
        )

    technical_pass = not failed_checks and not failed_vectors
    result: dict[str, Any] = {
        "schema": RESULT_SCHEMA,
        "integrity": "PASS",
        "technicalQualification": "PASS" if technical_pass else "FAIL",
        "productionEligibility": "FAIL",
        "selectedBroker": None,
        "profileId": baseline["profileId"],
        "profileSha256": baseline["profileSha256"],
        "phaseARunId": ATTEMPT_2_RUN_ID,
        "receiptSha256": receipt_sha256,
        "passedChecks": len(KUBERNETES_CHECKS) - len(failed_checks),
        "totalChecks": len(KUBERNETES_CHECKS),
        "failedChecks": failed_checks,
        "passedVectors": len(PHASE_B_VECTORS) - len(failed_vectors),
        "totalVectors": len(PHASE_B_VECTORS),
        "failedVectors": failed_vectors,
    }

    if require_production_authority:
        result["error"] = PRODUCTION_REFUSAL_MESSAGE
        return result, 1

    if not technical_pass and not allow_failures:
        parts: list[str] = []
        if failed_checks:
            parts.append("checks=[" + ", ".join(failed_checks) + "]")
        if failed_vectors:
            parts.append("vectors=[" + ", ".join(failed_vectors) + "]")
        result["error"] = "technical qualification FAIL: " + "; ".join(parts)
        return result, 1

    return result, 0
