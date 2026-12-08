"""Fail-closed, non-authorizing Story 3.21 evidence contract (stdlib only)."""
from __future__ import annotations

import io
import tarfile
import hashlib
import json
import math
import re
from datetime import datetime
from pathlib import Path

SCENARIOS = (
    "crash-redelivery", "broker-restart", "durable-quarantine", "failed-diversion",
    "retention-expiry", "stable-id-deduplication", "app-topic-scopes", "tls-negative",
    "missing-secret", "secret-rotation", "cancellation-backpressure", "missing-bindings",
)
BROKERS = ("rabbitmq", "kafka")
SHA = re.compile(r"^[a-f0-9]{64}$")
IMAGE = re.compile(r"^[a-z0-9./_-]+@sha256:[a-f0-9]{64}$")
PRESSURE_QUEUE = "qualification-consumer-qualification.backpressure"
PRESSURE_POLICY = "qualification-bounded"
PRESSURE_PATTERN = "^" + re.escape(PRESSURE_QUEUE) + "$"
PRESSURE_DEFINITION = {"overflow": "reject-publish", "max-length": 4}
KAFKA_A1_PRESSURE_ERROR = "kafka server: Messages are rejected since there are fewer in-sync replicas than required"
KAFKA_B1_DENY_AUDIT_PATTERN = re.compile(
    r"(?m)^[^\n]*\]\s+INFO\s+Principal = User:CN=client is Denied Operation = Write [^\n]* on resource = Topic:LITERAL:qualification\.events for request = Produce\b[^\n]*\(kafka\.authorizer\.logger\)"
)
KAFKA_B1_V3_DENY_AUDIT_PATTERN = re.compile(
    r"(?m)^[^\n]*\]\s+INFO\s+Principal = User:CN=client is Denied operation = WRITE [^\n]* on resource = Topic:LITERAL:qualification\.events for request = Produce\b[^\n]*\(kafka\.authorizer\.logger\)"
)


def kafka_b1_deny_audit_pattern(version: int) -> re.Pattern[str]:
    """Select the exact version-bound Kafka StandardAuthorizerData DENY audit pattern."""
    if _is_int(version) and version == 2:
        return KAFKA_B1_DENY_AUDIT_PATTERN
    if _is_int(version) and version == 3:
        return KAFKA_B1_V3_DENY_AUDIT_PATTERN
    raise ValueError(f"unsupported Kafka B1 diagnosticVersion: {version!r}")
AUTHORIZER_LOG_FILE_CAPTURE_ARGV = [
    "/bin/sh",
    "-c",
    'found=0; for f in /opt/kafka/logs/kafka-authorizer.log.*; do [ -f "$f" ] || continue; found=1; cat "$f" || exit 1; done; '
    'if [ -f /opt/kafka/logs/kafka-authorizer.log ]; then found=1; cat /opt/kafka/logs/kafka-authorizer.log || exit 1; fi; '
    '[ "$found" -eq 1 ] || exit 44',
]
PRIVATE_KEY_PATTERN = re.compile(r"-----BEGIN [^-]*PRIVATE KEY-----")
PUBLISH_PORT_PATTERN = re.compile(r"^http://127\.0\.0\.1:([0-9]{1,5})/v1\.0/publish/")
BACKPRESSURE_TOPIC_PATTERN = re.compile(r"/publish/pubsub/qualification\.backpressure(?:\?|$)")
EVENTS_TOPIC_PATTERN = re.compile(r"/publish/pubsub/qualification\.events(?:\?|$)")


def _is_int(value) -> bool:
    return type(value) is int


def kafka_min_isr_effective(output: str) -> bool:
    """Require stock kafka-configs.sh --describe --all to show dynamic min.insync.replicas=2 for qualification.backpressure."""
    return (isinstance(output, str)
            and bool(re.search(r"(?m)^[^\n]*topic\s+qualification\.backpressure\b", output))
            and bool(re.search(r"(?m)^\s*min\.insync\.replicas=2\b", output))
            and "DYNAMIC_TOPIC_CONFIG:min.insync.replicas=2" in output)


def kafka_min_isr_restored(output: str) -> bool:
    """Require stock kafka-configs.sh --describe --all to show restored min.insync.replicas=1 for qualification.backpressure."""
    return (isinstance(output, str)
            and bool(re.search(r"(?m)^[^\n]*topic\s+qualification\.backpressure\b", output))
            and bool(re.search(r"(?m)^\s*min\.insync\.replicas=1\b", output))
            and not re.search(r"(?m)^\s*min\.insync\.replicas=(?!1\b)\d+\b", output)
            and "DYNAMIC_TOPIC_CONFIG:min.insync.replicas=" not in output)


def _kafka_backpressure_partition_state(output: str) -> tuple[set[str], set[str]] | None:
    """Parse stock kafka-topics.sh --describe output for RF=2 qualification.backpressure partition 0."""
    if not isinstance(output, str):
        return None
    header_lines = re.findall(
        r"(?m)^\s*Topic:\s+qualification\.backpressure(?=\s|$)[^\n]*(?<=\s)PartitionCount:\s*[0-9]+(?=\s|$)[^\n]*$",
        output,
    )
    if len(header_lines) != 1 or not re.search(
        r"(?m)^\s*Topic:\s+qualification\.backpressure(?=\s|$)[^\n]*(?<=\s)PartitionCount:\s*1(?=\s|$)[^\n]*(?<=\s)ReplicationFactor:\s*2(?=\s|$)",
        header_lines[0],
    ):
        return None
    partition_lines = re.findall(
        r"(?m)^\s*Topic:\s+qualification\.backpressure(?=\s|$)[^\n]*(?<=\s)Partition:\s*[0-9]+(?=\s|$)[^\n]*$",
        output,
    )
    if len(partition_lines) != 1:
        return None
    match = re.search(
        r"(?m)^\s*Topic:\s+qualification\.backpressure(?=\s|$)[^\n]*(?<=\s)Partition:\s*0(?=\s|$)[^\n]*(?<=\s)Leader:\s*1(?=\s|$)[^\n]*(?<=\s)Replicas:\s*([0-9]+(?:,[0-9]+)*)(?=\s|$)[^\n]*(?<=\s)Isr:\s*([0-9]+(?:,[0-9]+)*)(?=\s|$)",
        partition_lines[0],
    )
    if not match:
        return None
    replicas = match.group(1).split(",")
    isr = match.group(2).split(",")
    if len(replicas) != len(set(replicas)) or len(isr) != len(set(isr)):
        return None
    return set(replicas), set(isr)


def kafka_isr_degraded(output: str) -> bool:
    """Require RF=2 qualification.backpressure partition 0 to have shrunk to leader-only ISR={1}."""
    state = _kafka_backpressure_partition_state(output)
    return state is not None and state[0] == {"1", "2"} and state[1] == {"1"}


def kafka_isr_recovered(output: str) -> bool:
    """Require RF=2 qualification.backpressure partition 0 to have recovered full ISR={1, 2}."""
    state = _kafka_backpressure_partition_state(output)
    return state is not None and state[0] == {"1", "2"} and state[1] == {"1", "2"}


def _http_publish_port(command: dict) -> int | None:
    argv = command.get("argv")
    if not isinstance(argv, list) or len(argv) < 3 or argv[0] != "HTTP":
        return None
    match = PUBLISH_PORT_PATTERN.match(str(argv[2]))
    return int(match.group(1)) if match else None


def rabbitmq_pressure_effective(output: str) -> bool:
    """Require the actual queue's effective policy, rather than a policy command success."""
    rows = [row for row in json.loads(output) if row.get("name") == PRESSURE_QUEUE]
    if len(rows) != 1:
        return False
    definition = rows[0].get("effective_policy_definition", {})
    if isinstance(definition, list):
        definition = dict(definition)
    return isinstance(definition, dict) and rows[0].get("policy") == PRESSURE_POLICY and all(definition.get(key) == value for key, value in PRESSURE_DEFINITION.items())


def missing_binding_absent(broker: str, output: str) -> bool:
    """Observe physical absence beside a positive existing topic/binding control."""
    if broker == "rabbitmq":
        rows = json.loads(output)
        if not isinstance(rows, list) or not all(isinstance(row, dict) and "source_name" in row for row in rows):
            raise ValueError("missing-bindings: invalid RabbitMQ binding inventory")
        topics = {row["source_name"] for row in rows}
    else:
        topics = set(output.splitlines())
    if "qualification.events" not in topics:
        raise ValueError("missing-bindings: positive physical binding/topic control is absent")
    return "qualification.missing-binding" not in topics


def attributable_denial(broker: str, publication: dict) -> bool:
    """A transport failure or generic HTTP 500 never establishes broker authorization denial."""
    if not 400 <= publication["httpStatus"] < 599:
        return False
    try:
        response = json.loads(publication["output"])
    except (ValueError, TypeError):
        return False
    if not isinstance(response, dict) or not isinstance(response.get("details"), list):
        return False
    for detail in response.get("details", []):
        if (detail.get("@type") != "type.googleapis.com/google.rpc.ErrorInfo" or detail.get("domain") != "dapr.io"
                or detail.get("reason") != "DAPR_PUBSUB_PUBLISH_MESSAGE" or detail.get("metadata", {}).get("topic") != "qualification.events"):
            continue
        error = detail["metadata"].get("error", "")
        if broker == "kafka" and error == "kafka server: The client is not authorized to access this topic":
            return True
        if broker == "rabbitmq" and re.search(r"Exception \(403\).*ACCESS_REFUSED", error):
            return True
    return False


def pressure_rejection(broker: str, publication: dict, *, diagnostic_version: int = 1) -> bool:
    """Only explicit broker pressure/negative-confirm errors count; timeouts stay uncertain."""
    if not 400 <= publication.get("httpStatus", 599) < 599:
        return False
    try:
        response = json.loads(publication.get("output", ""))
    except (ValueError, TypeError):
        return False
    if not isinstance(response, dict) or not isinstance(response.get("details"), list):
        return False
    if diagnostic_version in (2, 3):
        if broker != "kafka":
            return False
        expected = KAFKA_A1_PRESSURE_ERROR
    elif diagnostic_version == 1:
        expected = "did not receive confirmation of publishing" if broker == "rabbitmq" else "kafka server: The throttling quota has been exceeded"
    else:
        return False
    return any(isinstance(detail, dict) and detail.get("@type") == "type.googleapis.com/google.rpc.ErrorInfo"
        and detail.get("domain") == "dapr.io" and detail.get("reason") == "DAPR_PUBSUB_PUBLISH_MESSAGE"
        and detail.get("metadata", {}).get("topic") == "qualification.backpressure"
        and detail["metadata"].get("error") == expected for detail in response["details"])


def kafka_group_available(command: dict) -> bool:
    """An empty/missing group response is recorded explicitly as unavailable."""
    output = command.get("output", "")
    return command.get("exitCode") == 0 and "CURRENT-OFFSET" in output and "LOG-END-OFFSET" in output and bool(re.search(
        r"^qualification-consumer\s+qualification[.]backpressure\s+[0-9]+\s+[0-9]+\s+[0-9]+\s+", output, re.M))


def reconcile_publications(publications: list, readback: dict) -> list:
    """Retain exact IDs, including uncertain/rejected requests, against one bounded Dapr readback."""
    return [{"id": row["id"], "httpStatus": row["status"],
             "receiptCount": sum(item["id"] == row["id"] and item["kind"] == "receipt" for item in readback["ledger"]),
             "effectCount": sum(item["id"] == row["id"] and item["kind"] == "effect" for item in readback["ledger"])} for row in publications]


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def write_json(path: Path, value: object) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, sort_keys=True) + "\n", encoding="utf-8")


def safe_file(root: Path, name: str) -> Path:
    if not isinstance(name, str) or not name or Path(name).is_absolute():
        raise ValueError(f"invalid retained path: {name!r}")
    path = root / name
    if ".." in Path(name).parts or path.is_symlink() or not path.resolve().is_relative_to(root.resolve()):
        raise ValueError(f"escaping retained path: {name}")
    if not path.is_file():
        raise ValueError(f"missing retained file: {name}")
    return path


def validate_profile(profile: dict, root: Path) -> None:
    runtime = profile["runtime"]
    version = runtime["version"]
    if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) or tuple(map(int, version.split("."))) < (1, 18, 3):
        raise ValueError("runtime.version: production floor is 1.18.3")
    from dapr_runtime_qualification import (APPROVED, CANDIDATE_IDENTITIES, CONFIG_1192, INTAKE_1192,
        KAFKA_ONLY_1192_PROFILES, PLATFORM_PROFILE, PLATFORM_1192_PROFILE, profile_brokers,
        profile_diagnostic_version, profile_path, source_input)
    selected = (version, runtime["cliVersion"], runtime["componentsVersion"])
    selected_profile = profile_path(profile)
    versioned_platform = selected_profile == PLATFORM_1192_PROFILE
    kafka_only = selected_profile in KAFKA_ONLY_1192_PROFILES
    versioned = versioned_platform or kafka_only
    expected_brokers = profile_brokers(profile)
    expected_diag_version = profile_diagnostic_version(profile)
    if selected_profile == PLATFORM_PROFILE and selected != ('1.19.1', '1.19.1', '1.19.0'):
        raise ValueError('profileId: platform profile requires its exact immutable runtime tuple')
    if versioned:
        if selected != ('1.19.2', '1.19.1', '1.19.2'):
            raise ValueError('profileId: platform profile requires its exact immutable runtime tuple')
        intake_file = safe_file(root, INTAKE_1192)
        if digest(intake_file) != 'c6d02b1f73a733a5bae6c23789ea99138579b3c7c797ff80dc738a72c0ec8d21':
            raise ValueError('runtime: immutable 1.19.2 intake lock differs')
        intake = json.loads(intake_file.read_text())
        if versioned_platform:
            if (any(value != profile.get(key) for key, value in intake.items() if key != 'inputs')
                    or any(profile['inputs'].get(name) != value for name, value in intake['inputs'].items())
                    or profile['inputs'].get(INTAKE_1192) != digest(intake_file)):
                raise ValueError('runtime: execution profile differs from the approved intake')
            if (profile['inputs'].get(CONFIG_1192) != 'b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b'
                    or profile.get('sdk') != {'version': '1.19.1', 'repository': 'dapr/dotnet-sdk',
                                             'commit': '70499eb50a5d24dd2511263feec23dac14077fc3'}
                    or profile.get('captureAdmission') != 'blocked'):
                raise ValueError('profile: comparison configuration, SDK or capture disposition differs')
        else:
            shared_keys = ('schemaVersion', 'purpose', 'target', 'executionStage', 'productionEligible',
                           'selectedBroker', 'runtime', 'openbao', 'topics', 'requiredScenarios', 'authority', 'chart')
            if (any(intake[key] != profile.get(key) for key in shared_keys)
                    or any(profile['images'].get(name) != intake['images'][name] for name in ('daprd', 'operator', 'injector', 'sentry', 'placement', 'scheduler', 'kafka'))
                    or any(profile['inputs'].get(name) != value for name, value in intake['inputs'].items() if 'rabbitmq' not in name)
                    or profile['inputs'].get(INTAKE_1192) != digest(intake_file)):
                raise ValueError('runtime: kafka-only profile differs from the approved intake')
            if (profile.get('brokers') != ['kafka']
                    or profile.get('diagnosticVersion') != expected_diag_version
                    or 'captureAdmission' in profile
                    or CONFIG_1192 in profile['inputs']
                    or any('rabbitmq' in name for name in profile['inputs'])
                    or profile.get('sdk') != {'version': '1.19.1', 'repository': 'dapr/dotnet-sdk',
                                             'commit': '70499eb50a5d24dd2511263feec23dac14077fc3'}):
                raise ValueError('profile: kafka-only broker scope, diagnosticVersion, SDK or capture disposition differs')
    elif selected not in APPROVED:
        raise ValueError("runtime: changed candidates require requalification")
    for key in ("binarySha256", "cliSha256"):
        if not SHA.fullmatch(runtime[key]):
            raise ValueError(f"runtime.{key}: missing immutable binary identity")
    if profile.get("productionEligible") is not False or profile.get("selectedBroker") is not None:
        raise ValueError("candidate inputs cannot select or authorize production")
    if profile.get("target") != "self-hosted-kubernetes" or profile.get("executionStage") != "local-docker-first-stage":
        raise ValueError("target/executionStage: local results cannot be Kubernetes proof")
    if profile.get("requiredScenarios") != list(SCENARIOS):
        raise ValueError("requiredScenarios: missing, duplicate or changed matrix")
    expected = {"daprd", "operator", "injector", "sentry", "placement", "scheduler", *expected_brokers}
    if set(profile["images"]) != expected:
        raise ValueError("images: incomplete runtime/control-plane/broker identities")
    for name, identity in profile["images"].items():
        if not IMAGE.fullmatch(identity["reference"]):
            raise ValueError(f"images.{name}.reference: mutable image")
        expected_version = "4.3.6-management" if name == "rabbitmq" else "4.3.1" if name == "kafka" else version
        if identity.get("version") != expected_version:
            raise ValueError(f"images.{name}.version: candidate version mismatch")
        retained = safe_file(root, identity["manifest"]["path"])
        actual = digest(retained)
        if actual != identity["manifest"]["sha256"] or actual != identity["reference"].split(":")[-1]:
            raise ValueError(f"images.{name}: retained OCI index digest mismatch")
        manifests = json.loads(retained.read_text())["manifests"]
        if not any(x.get("platform", {}).get("os") == "linux" and x["platform"].get("architecture") == "amd64" for x in manifests):
            raise ValueError(f"images.{name}: missing linux/amd64 child")
    if not IMAGE.fullmatch(profile["openbao"]["reference"]):
        raise ValueError("openbao.reference: mutable image")
    if not versioned and ({(x["repository"], x["tag"], x["commit"]) for x in runtime["sources"]} != APPROVED[selected]
                          or len(runtime["sources"]) != len(APPROVED[selected])):
        raise ValueError("runtime.sources: candidate source identity mismatch")
    if version == "1.19.1" or versioned:
        trusted = json.loads((Path(__file__).resolve().parents[1] / selected_profile).read_text())
        if (versioned or selected_profile == PLATFORM_PROFILE) and profile != trusted:
            raise ValueError('profile: platform identity or current source inventory differs from trusted owning checkout')
        if profile.get('inputs') != trusted['inputs']:
            raise ValueError('inputs: complete source inventory differs from trusted owning checkout')
        if versioned:
            indexed_images = {**profile["images"], "openbao": profile["openbao"]}
        else:
            for field in ("binarySha256", "cliSha256", "archives"):
                if runtime.get(field) != CANDIDATE_IDENTITIES[field]:
                    raise ValueError(f"runtime.{field}: official identity mismatch")
            if {name: identity["reference"] for name, identity in profile["images"].items()} != CANDIDATE_IDENTITIES["images"] or profile.get("chart") != CANDIDATE_IDENTITIES["chart"]:
                raise ValueError("images/chart: official identity mismatch")
            indexed_images = profile["images"]
        for name, identity in indexed_images.items():
            index = safe_file(root, identity["manifest"]["path"])
            if versioned and identity["reference"].rsplit(":", 1)[-1] != digest(index):
                raise ValueError(f"images.{name}: retained OCI index digest mismatch")
            manifests = json.loads(index.read_text())["manifests"]
            for architecture in ("amd64", "arm64"):
                matches = [x for x in manifests if x.get("platform", {}).get("os") == "linux" and x["platform"].get("architecture") == architecture]
                if len(matches) != 1 or not re.fullmatch(r"sha256:[a-f0-9]{64}", matches[0].get("digest", "")):
                    raise ValueError(f"images.{name}: missing/ambiguous linux/{architecture} child")
                if versioned or name not in BROKERS:
                    child = identity["children"][architecture]
                    if child["digest"] != matches[0]["digest"] or "sha256:" + digest(safe_file(root, child["path"])) != child["digest"]:
                        raise ValueError(f"images.{name}: child digest mismatch")
        chart = profile["chart"]
        data = safe_file(root, chart["path"]).read_bytes()
        if hashlib.sha256(data).hexdigest() != chart["sha256"]:
            raise ValueError("chart: archive hash mismatch")
        with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as archive:
            metadata = archive.extractfile("dapr/Chart.yaml").read().decode()
        for field in ("version", "appVersion"):
            match = re.search(r"^" + field + r":\s*[\"']?([^\s\"']+)", metadata, re.M)
            if not match or match[1] != version or chart[field] != version:
                raise ValueError(f"chart.{field}: runtime mismatch")
        gomod = next((name for name in profile["inputs"] if name.endswith(f"/{version}/dapr-dapr-go.mod")), None)
        if not gomod or f"github.com/dapr/components-contrib v{runtime['componentsVersion']}" not in safe_file(root, gomod).read_text():
            raise ValueError("runtime: embedded components source mismatch")
        for binary, archive in runtime["archives"].items():
            checksum = safe_file(root, archive["checksumPath"]).read_text().split()[0]
            if checksum != archive["sha256"] or not SHA.fullmatch(checksum):
                raise ValueError(f"runtime.{binary}: release checksum mismatch")
    for name, expected_hash in profile["inputs"].items():
        if digest(source_input(profile, root, name, expected_hash)) != expected_hash:
            raise ValueError(f"inputs.{name}: source/component bytes drifted")
    if not profile["inputs"]:
        raise ValueError("inputs: source/component inventory is empty")


def evaluate(scenario: str, observation: dict) -> bool:
    """Recompute conclusions from observations; producer PASS flags are never proof."""
    if observation.get("blockedBy"):
        return False
    o = observation
    if scenario == "crash-redelivery":
        return o["receiptCount"] >= 2 and o["effectCount"] == 1 and o["crashExitCode"] == 86 and o["sameId"] is True
    if scenario == "broker-restart":
        return o["beforeContainerId"] == o["afterContainerId"] and o["effectCount"] == 1 and o["publishedWhileOffline"] is True
    if scenario == "durable-quarantine":
        return o["poisonReceipts"] >= 1 and o["quarantineEffects"] == 1 and o["survivedRestart"] is True
    if scenario == "failed-diversion":
        return o["denialObserved"] is True and o["quarantineEffects"] == 0 and o["sourceRecoveredAfterRestart"] is True
    if scenario == "retention-expiry":
        return o["controlEffects"] == 1 and o["expiredEffects"] == 0 and o["outageSeconds"] >= 3 and o["brokerRetentionObserved"] is True
    if scenario == "stable-id-deduplication":
        return o["receiptCount"] >= 2 and o["effectCount"] == 1 and o["sameId"] is True
    if scenario == "app-topic-scopes":
        return o["allowedEffects"] == 1 and o["forbiddenAppStatus"] in (400, 401, 403, 404) and o["forbiddenTopicStatus"] in (400, 401, 403, 404) and o["forbiddenSubscriptions"] == 0
    if scenario in ("tls-negative", "missing-secret"):
        return o["allowedEffects"] == 1 and o["negativeReady"] is False and o["negativeExitedNaturally"] is True and o["negativeExitCode"] not in (None, 0) and o["diagnosticMatched"] is True
    if scenario == "secret-rotation":
        if _is_int(o.get("diagnosticVersion")) and o["diagnosticVersion"] in (2, 3):
            iso = o.get("rotationIsolation") if isinstance(o.get("rotationIsolation"), dict) else {}
            return (
                o.get("oldGenerationDenied") is True
                and o.get("brokerAuditDenyMatched") is True
                and _is_int(o.get("preRotationPublishStatus")) and o["preRotationPublishStatus"] == 204
                and type(o.get("preRotationElapsedSeconds")) in (int, float)
                and math.isfinite(o["preRotationElapsedSeconds"])
                and 0 <= o["preRotationElapsedSeconds"] < 2.5
                and _is_int(o.get("preRotationEffects")) and o["preRotationEffects"] == 1
                and _is_int(o.get("preRotationReceiptCount")) and o["preRotationReceiptCount"] == 1
                and _is_int(o.get("newPublishStatus")) and o["newPublishStatus"] == 204
                and _is_int(o.get("newGenerationEffects")) and o["newGenerationEffects"] == 1
                and _is_int(o.get("staleReceiptCount")) and o["staleReceiptCount"] == 0
                and _is_int(o.get("staleEffects")) and o["staleEffects"] == 0
                and o.get("controlledRestart") is True
                and iso.get("oldPublisherAlivePreRotation") is True
                and iso.get("oldPublisherAlivePreStale") is True
                and iso.get("oldPublisherAlivePostStale") is True
            )
        return o["oldGenerationDenied"] is True and o["newGenerationEffects"] == 1 and o["controlledRestart"] is True
    if scenario == "cancellation-backpressure":
        if _is_int(o.get("diagnosticVersion")) and o["diagnosticVersion"] in (2, 3):
            return (
                o.get("cancelled") is True
                and type(o.get("boundedSeconds")) in (int, float)
                and math.isfinite(o["boundedSeconds"])
                and 0 <= o["boundedSeconds"] <= 10
                and o.get("negativeConfirmRejected") is True
                and _is_int(o.get("acknowledgedBeforeCount")) and o["acknowledgedBeforeCount"] == 2
                and _is_int(o.get("acknowledgedAfterCount")) and o["acknowledgedAfterCount"] == 2
                and _is_int(o.get("acknowledgedCount")) and o["acknowledgedCount"] >= 4
                and _is_int(o.get("acknowledgedLoss")) and o["acknowledgedLoss"] == 0
                and _is_int(o.get("rejectedPersistedEffects")) and o["rejectedPersistedEffects"] == 0
            )
        return o["cancelled"] is True and o["boundedSeconds"] <= 10 and o["negativeConfirmRejected"] is True and o["acknowledgedLoss"] == 0
    if scenario == "missing-bindings":
        return 400 <= o["unboundPublishStatus"] < 599 and o["allowedEffects"] == 1 and o["bindingAbsent"] is True
    raise ValueError(f"unknown scenario: {scenario}")


def validate_observations(scenario: str, observation: dict, readback: dict, diagnostic: dict, commands: list, *,
                          require_diagnostics: bool = False, expected_version: int = 1, directory: Path | None = None) -> None:
    """Bind producer counters to retained HTTP/Dapr state bytes and broker commands."""
    if observation.get("blockedBy"):
        return
    if "diagnosticVersion" in observation and (not _is_int(observation["diagnosticVersion"]) or observation["diagnosticVersion"] != expected_version):
        raise ValueError(f"{scenario}: diagnosticVersion {observation['diagnosticVersion']!r} differs from profile diagnosticVersion {expected_version}")
    if expected_version in (2, 3) and scenario in ("secret-rotation", "cancellation-backpressure", "missing-bindings"):
        if not _is_int(observation.get("diagnosticVersion")) or observation["diagnosticVersion"] != expected_version:
            raise ValueError(f"{scenario}: missing versioned broker diagnostics (expected {expected_version})")
    index = readback.get("commandReceipt")
    if not isinstance(index, int) or not 0 <= index < len(commands):
        raise ValueError(f"{scenario}: missing readback command binding")
    command = commands[index]
    body = {k: v for k, v in readback.items() if k != "commandReceipt"}
    if command.get("httpStatus") != 200 or not command["argv"][-1].endswith("/readback") or json.loads(command["output"]) != body:
        raise ValueError(f"{scenario}: application HTTP readback contradicts receipt")
    if readback.get("stateComponent") != "qualification-state" or readback.get("stateReadback", {}).get("status") not in (200, 204):
        raise ValueError(f"{scenario}: persisted Dapr state end-state is absent")
    ledger = readback["ledger"]
    effects = [row for row in ledger if row.get("kind") == "effect"]
    if effects != readback["stateReadback"]["value"]:
        raise ValueError(f"{scenario}: effect ledger contradicts Dapr state readback")
    event_id = observation.get("messageId")
    rows = [row for row in ledger if row.get("id") == event_id]
    count = sum(row["kind"] == "effect" for row in rows)
    counts = {"effectCount": count, "allowedEffects": count, "controlEffects": count, "newGenerationEffects": count,
              "quarantineEffects": sum(row["kind"] == "effect" and row["route"] == "/quarantine" for row in rows),
              "receiptCount": sum(row["kind"] == "receipt" for row in rows),
              "poisonReceipts": sum(row["kind"] == "receipt" and row["route"] == "/poison" for row in rows),
              "expiredEffects": sum(row["kind"] == "effect" and row["id"] == observation.get("expiredMessageId") for row in ledger)}
    for field, expected in counts.items():
        if field in observation and observation[field] != expected:
            raise ValueError(f"{scenario}.{field}: contradicts persisted readback")
    if "sameId" in observation and observation["sameId"] != bool(rows and all(row["id"] == row.get("messageId") for row in rows)):
        raise ValueError(f"{scenario}.sameId: CloudEvent identity differs from MessageId")
    index = diagnostic.get("commandReceipt")
    if not isinstance(index, int) or not 0 <= index < len(commands):
        raise ValueError(f"{scenario}: missing broker diagnostic command binding")
    command = commands[index]
    if diagnostic.get("output") != command.get("output") or diagnostic.get("exitCode") != command.get("exitCode") or command["argv"][:2] != ["docker", "exec"]:
        raise ValueError(f"{scenario}: broker diagnostic contradicts command receipt")
    if evaluate(scenario, observation) and diagnostic["exitCode"] != 0:
        raise ValueError(f"{scenario}: passing result lacks successful broker diagnostics")
    def publication(message_id):
        matches = [
            row for row in commands
            if isinstance(row.get("argv"), list) and row["argv"]
            and row["argv"][0] == "HTTP" and "/publish/" in str(row["argv"][-1])
            and isinstance(row.get("input"), dict) and row["input"].get("id") == message_id
        ]
        if not matches:
            raise ValueError(f"{scenario}: missing publication command binding")
        return matches[-1]

    if event_id:
        publication(event_id)
    if scenario == "crash-redelivery" and not any(row.get("exitCode") == observation["crashExitCode"] and any(str(argument).endswith("dapr_broker_probe.py") for argument in row["argv"]) for row in commands):
        raise ValueError("crash-redelivery: missing crashed application process receipt")
    if scenario in ("broker-restart", "durable-quarantine", "failed-diversion"):
        index = observation.get("restartReceipt")
        if not isinstance(index, int) or not 0 <= index < len(commands) or commands[index]["argv"][:2] != ["docker", "restart"] or commands[index]["exitCode"] != 0:
            raise ValueError(f"{scenario}: missing broker restart receipt")
        restarted_at = datetime.fromisoformat(commands[index]["endedUtc"])
        if scenario == "broker-restart" and observation["publishedWhileOffline"] != (publication(event_id)["httpStatus"] < 300):
            raise ValueError("broker-restart: publish acknowledgement contradicts HTTP receipt")
        if scenario == "durable-quarantine":
            survived = any(row["kind"] == "effect" and row["route"] == "/quarantine" and datetime.fromisoformat(row["persistedUtc"]) >= restarted_at for row in rows)
            if observation["survivedRestart"] != survived:
                raise ValueError("durable-quarantine: capture does not follow broker restart")
        if scenario == "failed-diversion":
            recovered = any(row["kind"] == "receipt" and datetime.fromisoformat(row["receivedUtc"]) >= restarted_at for row in rows)
            denied = any(re.search(r"(not allowed|denied|forbidden).*qualification[.]quarantine-denied|qualification[.]quarantine-denied.*(not allowed|denied|forbidden)", row.get("output", ""), re.I) for row in commands if "--app-id" in row["argv"])
            if observation["sourceRecoveredAfterRestart"] != recovered or observation["denialObserved"] != denied:
                raise ValueError("failed-diversion: recovery/denial contradicts native receipts")
    if scenario == "app-topic-scopes":
        for field, id_field in (("forbiddenAppStatus", "forbiddenAppMessageId"), ("forbiddenTopicStatus", "forbiddenTopicMessageId")):
            if publication(observation[id_field])["httpStatus"] != observation[field]:
                raise ValueError(f"app-topic-scopes.{field}: denial contradicts HTTP receipt")
        metadata = [json.loads(row["output"]) for row in commands if row.get("httpStatus") == 200 and row["argv"][-1].endswith("/v1.0/metadata")]
        forbidden = [row for row in metadata if row.get("id") == "qualification-forbidden"]
        if not forbidden or observation["forbiddenSubscriptions"] != len(forbidden[-1].get("subscriptions", [])):
            raise ValueError("app-topic-scopes: subscription denial contradicts loaded metadata")
    if scenario in ("tls-negative", "missing-secret"):
        processes = [row for row in commands if "--resources-path" in row["argv"] and row["argv"][row["argv"].index("--resources-path") + 1] == observation["negativeResourceDirectory"]]
        if len(processes) != 1 or (observation["negativeExitedNaturally"] and processes[0]["exitCode"] != observation["negativeExitCode"]):
            raise ValueError(f"{scenario}: wrong negative sidecar receipt")
        matched = bool(re.search("certificate|failed to get secret|permission denied|not allowed", processes[0]["output"], re.I))
        if observation["diagnosticMatched"] != matched:
            raise ValueError(f"{scenario}: diagnostic contradicts sidecar receipt")
    if scenario == "secret-rotation":
        stale_id = observation["staleMessageId"]
        status = publication(stale_id)["httpStatus"]
        if _is_int(observation.get("diagnosticVersion")) and observation["diagnosticVersion"] in (2, 3):
            diag_ver = observation["diagnosticVersion"]
            if observation["broker"] != "kafka":
                raise ValueError(f"secret-rotation: diagnosticVersion {diag_ver} is only admitted for kafka")
            pre_id = observation["preRotationMessageId"]
            int_fields = ("preRotationEffects", "preRotationReceiptCount", "staleReceiptCount", "staleEffects",
                          "stalePublishStatus", "preRotationPublishStatus", "newPublishStatus", "newGenerationEffects")
            if any(not _is_int(observation.get(field)) for field in int_fields):
                raise ValueError(f"secret-rotation: v{diag_ver} integer counters must be exact integers")
            if (observation.get("preRotationEffects") != sum(row["id"] == pre_id and row["kind"] == "effect" for row in ledger)
                    or observation.get("preRotationReceiptCount") != sum(row["id"] == pre_id and row["kind"] == "receipt" for row in ledger)
                    or observation.get("staleReceiptCount") != sum(row["id"] == stale_id and row["kind"] == "receipt" for row in ledger)
                    or observation.get("staleEffects") != sum(row["id"] == stale_id and row["kind"] == "effect" for row in ledger)
                    or observation.get("stalePublishStatus") != status
                    or observation.get("preRotationPublishStatus") != publication(pre_id)["httpStatus"]
                    or observation.get("newPublishStatus") != publication(event_id)["httpStatus"]):
                raise ValueError(f"secret-rotation: v{diag_ver} rotation counters contradict receipts or readback")
        else:
            rejection = attributable_denial(observation["broker"], publication(stale_id)) if observation.get("diagnosticVersion") == 1 else 400 <= status < 599
            denied = rejection and not any(row["id"] == stale_id and row["kind"] == "effect" for row in ledger)
            if observation["oldGenerationDenied"] != denied or observation["stalePublishStatus"] != status:
                raise ValueError("secret-rotation: old-generation denial contradicts receipts")
    if scenario == "cancellation-backpressure":
        results = observation["publishResults"]
        if any(publication(row["id"])["httpStatus"] != row["status"] for row in results):
            raise ValueError("cancellation-backpressure: status contradicts HTTP receipt")
        loss = sum(row["status"] < 300 and not any(effect["id"] == row["id"] for effect in effects) for row in results)
        cancelled = publication(observation["cancelledMessageId"])["httpStatus"] == 599
        if _is_int(observation.get("diagnosticVersion")) and observation["diagnosticVersion"] in (2, 3):
            diag_ver = observation["diagnosticVersion"]
            if observation["broker"] != "kafka":
                raise ValueError(f"cancellation-backpressure: diagnosticVersion {diag_ver} is only admitted for kafka")
            int_fields = ("acknowledgedBeforeCount", "acknowledgedAfterCount", "acknowledgedCount",
                          "acknowledgedLoss", "rejectedPersistedEffects")
            if any(not _is_int(observation.get(field)) for field in int_fields) or any(not _is_int(row.get("status")) for row in results):
                raise ValueError(f"cancellation-backpressure: v{diag_ver} A1 counters must be exact integers")
            pre_rows = observation.get("preFaultResults", [])
            fault_rows = observation.get("faultResults", [])
            post_rows = observation.get("postFaultResults", [])
            non_ack_ids = {row["id"] for row in results if row["status"] >= 300}
            rejected_persisted = sum(item["id"] in non_ack_ids and item["kind"] == "effect" for item in ledger)
            rejected = bool(fault_rows) and all(
                pressure_rejection("kafka", publication(row["id"]), diagnostic_version=diag_ver) for row in fault_rows)
            if (observation["acknowledgedLoss"] != loss
                    or observation["cancelled"] != cancelled
                    or observation["negativeConfirmRejected"] != rejected
                    or observation.get("acknowledgedBeforeCount") != sum(row["status"] == 204 for row in pre_rows)
                    or observation.get("acknowledgedAfterCount") != sum(row["status"] == 204 for row in post_rows)
                    or observation.get("acknowledgedCount") != sum(row["status"] < 300 for row in results)
                    or observation.get("rejectedPersistedEffects") != rejected_persisted):
                raise ValueError(f"cancellation-backpressure: v{diag_ver} A1 counters contradict receipts or readback")
        else:
            rejected = any(pressure_rejection(observation["broker"], publication(row["id"])) for row in results) if observation.get("diagnosticVersion") == 1 else any(400 <= row["status"] < 599 for row in results)
            if observation["acknowledgedLoss"] != loss or observation["cancelled"] != cancelled or observation["negativeConfirmRejected"] != rejected:
                raise ValueError("cancellation-backpressure: loss/cancellation contradicts receipts")
            if observation["broker"] == "kafka":
                quota = commands[observation["quotaReceipt"]]
                if quota["exitCode"] != 0 or quota["argv"][:2] != ["docker", "exec"] or "producer_byte_rate=1024" not in quota["argv"] or "qualification" not in quota["argv"]:
                    raise ValueError("cancellation-backpressure: missing executed Kafka quota fault")
    if scenario == "missing-bindings" and publication(observation["unboundMessageId"])["httpStatus"] != observation["unboundPublishStatus"]:
        raise ValueError("missing-bindings: rejection contradicts HTTP receipt")
    if scenario == "retention-expiry" and observation["broker"] == "kafka":
        offsets = [commands[index] for index in observation["offsetReceipts"]]
        if not offsets or any(row["argv"][:2] != ["docker", "exec"] or not any("kafka-get-offsets.sh" in argument for argument in row["argv"]) for row in offsets):
            raise ValueError("retention-expiry: missing native Kafka offset receipt")
        native_expiry = any(row["exitCode"] == 0 and any(re.fullmatch(r"qualification[.]expiry:0:[1-9][0-9]*", line) for line in row.get("output", "").splitlines()) for row in offsets)
        replay = sum(row["kind"] == "receipt" for row in rows) > observation["beforeReplayReceiptCount"]
        if observation["brokerRetentionObserved"] != (native_expiry and replay):
            raise ValueError("retention-expiry: native Kafka evidence contradicts claim")
    if require_diagnostics or "diagnosticVersion" in observation:
        validate_scenario_diagnostics(scenario, observation, readback, diagnostic, commands,
                                      expected_version=expected_version, directory=directory)


def _has_forbidden_key_name(value) -> bool:
    if isinstance(value, dict):
        for key, item in value.items():
            raw = str(key).lower()
            normalized = re.sub(r"[_-]", "", raw)
            if "privatekey" in normalized or "clientkey" in normalized or "rotatedkey" in normalized or raw.endswith(".key"):
                return True
            if _has_forbidden_key_name(item):
                return True
    elif isinstance(value, list):
        return any(_has_forbidden_key_name(item) for item in value)
    return False


def validate_scenario_diagnostics(scenario: str, observation: dict, readback: dict, diagnostic: dict, commands: list, *,
                                  expected_version: int = 1, directory: Path | None = None) -> None:
    """Versioned candidate diagnostics never change original packet interpretation."""
    if scenario not in ("secret-rotation", "cancellation-backpressure", "missing-bindings"):
        return
    version = observation.get("diagnosticVersion")
    if not _is_int(version) or version != expected_version or version not in (1, 2, 3):
        raise ValueError(f"{scenario}: missing versioned broker diagnostics (expected {expected_version})")
    broker = observation["broker"]
    if version in (2, 3) and broker != "kafka":
        raise ValueError(f"{scenario}: diagnosticVersion {version} is only admitted for kafka")
    diag_argv = commands[diagnostic["commandReceipt"]].get("argv")
    target = diag_argv[:3] if isinstance(diag_argv, list) else []

    def command(index, *arguments, successful=True):
        if type(index) is not int or not 0 <= index < len(commands):
            raise ValueError(f"{scenario}: missing diagnostic command binding")
        row = commands[index]
        row_argv = row.get("argv")
        if (not isinstance(row_argv, list) or row_argv[:3] != target or target[:2] != ["docker", "exec"]
                or any(item not in row_argv[3:] for item in arguments) or (successful and row.get("exitCode") != 0)):
            raise ValueError(f"{scenario}: wrong broker diagnostic command")
        return row

    def publish_index(event_id):
        matches = [
            index for index, row in enumerate(commands)
            if isinstance(row.get("argv"), list) and row["argv"]
            and row["argv"][0] == "HTTP" and "/publish/" in str(row["argv"][-1])
            and isinstance(row.get("input"), dict) and row["input"].get("id") == event_id
        ]
        if len(matches) != 1:
            raise ValueError(f"{scenario}: ambiguous diagnostic publication binding")
        return matches[0]

    def wall_seconds(row):
        return (datetime.fromisoformat(row["endedUtc"]) - datetime.fromisoformat(row["startedUtc"])).total_seconds()

    if scenario == "missing-bindings":
        evidence = observation["bindingObservation"]
        indexes = [evidence["beforeReceipt"], evidence["afterReceipt"]]
        arguments = ("rabbitmqctl", "list_bindings", "source_name", "--formatter=json") if broker == "rabbitmq" else ("/opt/kafka/bin/kafka-topics.sh", "--list")
        absent = [missing_binding_absent(broker, command(index, *arguments)["output"]) for index in indexes]
        if not indexes[0] < publish_index(observation["unboundMessageId"]) < indexes[1] or observation["bindingAbsent"] != all(absent):
            raise ValueError("missing-bindings: physical absence contradicts observed inventories")
        return
    if scenario == "secret-rotation" and version in (2, 3):
        if len(target) < 3 or target[:2] != ["docker", "exec"]:
            raise ValueError("secret-rotation: invalid broker container target")
        if _has_forbidden_key_name(observation) or PRIVATE_KEY_PATTERN.search(json.dumps(observation)):
            raise ValueError("secret-rotation: private key material leaked in observation")
        if PRIVATE_KEY_PATTERN.search(json.dumps(readback)) or PRIVATE_KEY_PATTERN.search(json.dumps(diagnostic)):
            raise ValueError("secret-rotation: private key material leaked in readback or diagnostic")
        if any(PRIVATE_KEY_PATTERN.search(json.dumps(row)) for row in commands):
            raise ValueError("secret-rotation: private key material leaked in command receipts")
        pre_id = observation.get("preRotationMessageId")
        new_id = observation.get("messageId")
        stale_id = observation.get("staleMessageId")
        if not all(isinstance(item, str) and item for item in (pre_id, new_id, stale_id)) or len({pre_id, new_id, stale_id}) != 3:
            raise ValueError("secret-rotation: distinct pre-rotation, new, and stale message IDs are required")
        iso = observation.get("rotationIsolation")
        required_iso = {
            "oldPublisherPid", "newPublisherPid", "oldPublisherHttpPort", "newPublisherHttpPort",
            "oldCertSha256", "newCertSha256", "oldKvVersion", "newKvVersion", "kvVersionReceipt",
            "livenessReceipts", "oldPublisherAlivePreRotation", "oldPublisherAlivePreStale",
            "oldPublisherAlivePostStale", "coldCertRevocationClaimed", "wireCloudEventCorrelationClaimed",
        }
        if not isinstance(iso, dict) or set(iso) != required_iso:
            raise ValueError("secret-rotation: incomplete rotationIsolation witness")
        if iso["coldCertRevocationClaimed"] is not False or iso["wireCloudEventCorrelationClaimed"] is not False:
            raise ValueError("secret-rotation: Phase A cannot claim cold-cert revocation or wire CloudEvent correlation")
        old_pid, new_pid = iso["oldPublisherPid"], iso["newPublisherPid"]
        old_port, new_port = iso["oldPublisherHttpPort"], iso["newPublisherHttpPort"]
        if (type(old_pid) is not int or type(new_pid) is not int or old_pid <= 0 or new_pid <= 0 or old_pid == new_pid):
            raise ValueError("secret-rotation: old and new publisher PIDs must be distinct positive integers")
        if (type(old_port) is not int or type(new_port) is not int
                or not 1 <= old_port <= 65535 or not 1 <= new_port <= 65535 or old_port == new_port):
            raise ValueError("secret-rotation: old and new publisher HTTP ports must be distinct valid ports")
        if (not isinstance(iso["oldCertSha256"], str) or not isinstance(iso["newCertSha256"], str)
                or not SHA.fullmatch(iso["oldCertSha256"]) or not SHA.fullmatch(iso["newCertSha256"])
                or iso["oldCertSha256"] == iso["newCertSha256"]):
            raise ValueError("secret-rotation: old and new public certificate SHA-256 digests must be distinct")
        old_kv, new_kv = iso["oldKvVersion"], iso["newKvVersion"]
        if type(old_kv) is not int or type(new_kv) is not int or old_kv <= 0 or new_kv <= old_kv:
            raise ValueError("secret-rotation: OpenBao KV v2 version must strictly advance")
        kv_idx = iso["kvVersionReceipt"]
        if type(kv_idx) is not int or not 0 <= kv_idx < len(commands):
            raise ValueError("secret-rotation: missing OpenBao KV version receipt")
        kv_cmd = commands[kv_idx]
        if (kv_cmd.get("argv") != ["OPENBAO", "kv-version", "qualification-kafka", "rotated"]
                or kv_cmd.get("exitCode") != 0
                or json.loads(kv_cmd.get("output", "null")) != {"newVersion": new_kv, "oldVersion": old_kv}):
            raise ValueError("secret-rotation: OpenBao KV version receipt mismatch")
        liveness = iso["livenessReceipts"]
        if not isinstance(liveness, dict) or set(liveness) != {"preRotation", "preStale", "postStale"}:
            raise ValueError("secret-rotation: incomplete old_publisher liveness receipts")
        liveness_fields = (
            ("preRotation", "pre-rotation", "oldPublisherAlivePreRotation"),
            ("preStale", "pre-stale", "oldPublisherAlivePreStale"),
            ("postStale", "post-stale", "oldPublisherAlivePostStale"),
        )
        for key, phase, flag in liveness_fields:
            idx = liveness[key]
            if type(idx) is not int or not 0 <= idx < len(commands):
                raise ValueError(f"secret-rotation: missing {phase} liveness receipt")
            row = commands[idx]
            if row.get("argv") != ["PROCESS", "liveness", "old-publisher", phase] or row.get("exitCode") != 0:
                raise ValueError(f"secret-rotation: invalid {phase} liveness receipt")
            payload = json.loads(row.get("output", "null"))
            if (not isinstance(payload, dict) or payload.get("pid") != old_pid
                    or payload.get("httpPort") != old_port or type(payload.get("alive")) is not bool
                    or iso[flag] is not payload["alive"]):
                raise ValueError(f"secret-rotation: {phase} liveness contradicts old_publisher identity")
        evidence = observation.get("denialObservation")
        if not isinstance(evidence, dict):
            raise ValueError("secret-rotation: missing denialObservation")
        pre_idx = publish_index(pre_id)
        new_idx = publish_index(new_id)
        stale_idx = publish_index(stale_id)
        if (evidence.get("preRotationPublicationReceipt") != pre_idx
                or evidence.get("newPublicationReceipt") != new_idx
                or evidence.get("publicationReceipt") != stale_idx):
            raise ValueError("secret-rotation: publication receipt bindings differ")
        pre_cmd, new_cmd, stale_cmd = commands[pre_idx], commands[new_idx], commands[stale_idx]
        for pub_cmd in (pre_cmd, new_cmd, stale_cmd):
            if not EVENTS_TOPIC_PATTERN.search(str(pub_cmd["argv"][-1])):
                raise ValueError(f"secret-rotation: v{version} B1-lean publications must target qualification.events")
        if (_http_publish_port(pre_cmd) != old_port or _http_publish_port(stale_cmd) != old_port
                or _http_publish_port(new_cmd) != new_port):
            raise ValueError("secret-rotation: HTTP publish endpoints do not match isolated old/new publisher ports")
        publisher_ports = set()
        for row in commands:
            if row.get("exitCode") != 0:
                continue
            argv = row.get("argv")
            if isinstance(argv, list) and "--app-id" in argv and "--dapr-http-port" in argv:
                app_pos = argv.index("--app-id")
                port_pos = argv.index("--dapr-http-port")
                if app_pos + 1 < len(argv) and port_pos + 1 < len(argv) and argv[app_pos + 1] == "qualification-publisher":
                    if re.fullmatch(r"[0-9]+", str(argv[port_pos + 1])):
                        publisher_ports.add(int(argv[port_pos + 1]))
        if not {old_port, new_port}.issubset(publisher_ports):
            raise ValueError("secret-rotation: isolated publisher ports lack successful qualification-publisher sidecar receipts")
        bao_writes = [
            idx for idx in range(pre_idx + 1, kv_idx)
            if (isinstance(commands[idx].get("argv"), list)
                and len(commands[idx]["argv"]) == 3
                and commands[idx]["argv"][0] == "HTTP"
                and commands[idx]["argv"][1] in ("POST", "PUT")
                and str(commands[idx]["argv"][2]).endswith("/v1/secret/data/dapr/qualification-kafka")
                and commands[idx].get("exitCode") == 0
                and 200 <= commands[idx].get("httpStatus", 500) < 300)
        ]
        if not bao_writes:
            raise ValueError("secret-rotation: missing OpenBao secret write receipt before KV version advance")
        pre_elapsed = pre_cmd.get("elapsedSeconds")
        pre_wall = wall_seconds(pre_cmd)
        if (type(pre_elapsed) not in (int, float) or not math.isfinite(pre_elapsed) or pre_elapsed < 0
                or observation.get("preRotationElapsedSeconds") != pre_elapsed
                or abs(pre_elapsed - pre_wall) > 0.25):
            raise ValueError("secret-rotation: pre-rotation control timing contradicts HTTP receipt")
        stale_elapsed = stale_cmd.get("elapsedSeconds")
        stale_wall = wall_seconds(stale_cmd)
        if (type(stale_elapsed) not in (int, float) or not math.isfinite(stale_elapsed) or stale_elapsed < 0
                or abs(stale_elapsed - stale_wall) > 0.25):
            raise ValueError("secret-rotation: stale publish timing contradicts HTTP receipt")
        revocations = evidence.get("revocationReceipts")
        state_idx = evidence.get("stateReceipt")
        if (not isinstance(revocations, list) or not revocations
                or not all(type(item) is int for item in revocations)
                or len(set(revocations)) != len(revocations)
                or type(state_idx) is not int):
            raise ValueError("secret-rotation: revocation or ACL state receipts are absent or duplicated")
        revoked_events_topic = False
        for item in revocations:
            rev_cmd = command(item, "/opt/kafka/bin/kafka-acls.sh", "--add", "--deny-principal", "User:CN=client", "--operation", "All", "--topic")
            topic_pos = rev_cmd["argv"].index("--topic")
            if topic_pos + 1 < len(rev_cmd["argv"]) and rev_cmd["argv"][topic_pos + 1] == "qualification.events":
                revoked_events_topic = True
        if not revoked_events_topic:
            raise ValueError("secret-rotation: revocations must include qualification.events")
        state = command(state_idx, "/opt/kafka/bin/kafka-acls.sh", "--list", "--topic", "qualification.events")
        deny_present = bool(re.search(r"principal=User:CN=client,\s*host=\*,\s*operation=ALL,\s*permissionType=DENY", state["output"]))
        allow_rotated = bool(re.search(r"principal=User:CN=rotated,\s*host=\*,\s*operation=(WRITE|ALL),\s*permissionType=ALLOW", state["output"]))
        if not (deny_present and allow_rotated):
            raise ValueError("secret-rotation: broker ACL state lacks User:CN=client DENY or User:CN=rotated ALLOW")
        audit = evidence.get("auditLog")
        required_audit = {"source", "beforeReceipt", "afterReceipt", "beforeSha256", "afterSha256", "deltaPath", "deltaSha256", "truncated"}
        if not isinstance(audit, dict) or set(audit) != required_audit:
            raise ValueError("secret-rotation: incomplete broker authorizer audit witness")
        if audit["truncated"] is not False or audit["source"] not in ("authorizer-log-file", "container-stdout"):
            raise ValueError("secret-rotation: broker authorizer audit log must be untruncated")
        before_idx, after_idx = audit["beforeReceipt"], audit["afterReceipt"]
        if (type(before_idx) is not int or type(after_idx) is not int
                or not 0 <= before_idx < len(commands) or not 0 <= after_idx < len(commands)):
            raise ValueError("secret-rotation: missing broker authorizer audit command bindings")
        before_cmd, after_cmd = commands[before_idx], commands[after_idx]
        expected_audit_argv = [*target, *AUTHORIZER_LOG_FILE_CAPTURE_ARGV] if audit["source"] == "authorizer-log-file" else ["docker", "logs", target[2]]
        for log_cmd in (before_cmd, after_cmd):
            if log_cmd.get("exitCode") != 0:
                raise ValueError("secret-rotation: broker authorizer log capture failed")
            log_argv = log_cmd.get("argv")
            if not isinstance(log_argv, list):
                raise ValueError("secret-rotation: broker authorizer log capture command differs from exact untruncated contract")
            joined = " ".join(str(part) for part in log_argv)
            if any(flag in log_argv for flag in ("--tail", "--since")) or re.search(r"(?:^|\s)(?:--tail(?:=|\s)|--since(?:=|\s)|\btail\s|\bhead\s)", joined):
                raise ValueError("secret-rotation: truncated broker authorizer log capture is forbidden")
            if log_argv != expected_audit_argv:
                raise ValueError("secret-rotation: broker authorizer log capture command differs from exact untruncated contract")
        before_output, after_output = before_cmd.get("output"), after_cmd.get("output")
        if not isinstance(before_output, str) or not isinstance(after_output, str):
            raise ValueError("secret-rotation: broker authorizer log output must be UTF-8 text")
        if (hashlib.sha256(before_output.encode("utf-8")).hexdigest() != audit["beforeSha256"]
                or hashlib.sha256(after_output.encode("utf-8")).hexdigest() != audit["afterSha256"]):
            raise ValueError("secret-rotation: broker authorizer log hash contradicts command receipt")
        if not after_output.startswith(before_output):
            raise ValueError("secret-rotation: broker authorizer log is not a monotonic untruncated append")
        delta = after_output[len(before_output):]
        if PRIVATE_KEY_PATTERN.search(delta):
            raise ValueError("secret-rotation: private key material leaked in broker authorizer audit delta")
        if (audit["deltaPath"] != "kafka/secret-rotation/authorizer-audit-delta.log"
                or hashlib.sha256(delta.encode("utf-8")).hexdigest() != audit["deltaSha256"]):
            raise ValueError("secret-rotation: broker authorizer audit delta path or digest mismatch")
        if directory is not None and safe_file(directory, audit["deltaPath"]).read_bytes() != delta.encode("utf-8"):
            raise ValueError("secret-rotation: retained broker authorizer audit delta contradicts command receipts")
        matched = bool(kafka_b1_deny_audit_pattern(version).search(delta))
        if observation.get("brokerAuditDenyMatched") is not matched:
            raise ValueError("secret-rotation: StandardAuthorizerData INFO DENY match contradicts audit delta")
        if not (liveness["preRotation"] < pre_idx < kv_idx < new_idx < min(revocations) <= max(revocations)
                < state_idx < before_idx < liveness["preStale"] < stale_idx < liveness["postStale"] < after_idx
                < readback["commandReceipt"]):
            raise ValueError("secret-rotation: B1-lean command ordering invariant violated")
        expected_denied = (
            attributable_denial("kafka", stale_cmd)
            and stale_elapsed <= 5
            and matched
            and observation.get("staleReceiptCount") == 0
            and observation.get("staleEffects") == 0
        )
        if observation.get("oldGenerationDenied") is not expected_denied:
            raise ValueError(f"secret-rotation: old-generation denial contradicts v{version} B1-lean evidence")
        publications = [
            {"id": pre_id, "status": observation["preRotationPublishStatus"]},
            {"id": new_id, "status": observation["newPublishStatus"]},
            {"id": stale_id, "status": observation["stalePublishStatus"]},
        ]
    elif scenario == "secret-rotation":
        evidence = observation["denialObservation"]
        index = publish_index(observation["staleMessageId"])
        if evidence["publicationReceipt"] != index:
            raise ValueError("secret-rotation: stale denial publication binding differs")
        revocations = evidence["revocationReceipts"]
        if not revocations or not all(type(item) is int and item < evidence["stateReceipt"] < index for item in revocations):
            raise ValueError("secret-rotation: revocation command order is absent")
        if broker == "rabbitmq":
            for item in revocations:
                command(item, "rabbitmqctl", "delete_user", "qualification")
            state = command(evidence["stateReceipt"], "rabbitmqctl", "list_users", "--formatter=json")
            users = {row["user"] for row in json.loads(state["output"])}
            revoked = "qualification" not in users and "qualification-v2" in users
        else:
            for item in revocations:
                command(item, "/opt/kafka/bin/kafka-acls.sh", "--add", "--deny-principal", "User:CN=client", "--operation", "All", "--topic")
            state = command(evidence["stateReceipt"], "/opt/kafka/bin/kafka-acls.sh", "--list", "--topic", "qualification.events")
            revoked = bool(re.search(r"principal=User:CN=client,\s*host=\*,\s*operation=ALL,\s*permissionType=DENY", state["output"]))
        if not revoked:
            raise ValueError("secret-rotation: broker revocation state is unobserved")
        publications = [{"id": observation["messageId"], "status": observation["newPublishStatus"]},
                        {"id": observation["staleMessageId"], "status": observation["stalePublishStatus"]}]
    elif version in (2, 3):
        if len(target) < 3 or target[:2] != ["docker", "exec"]:
            raise ValueError("cancellation-backpressure: invalid broker container target")
        pre_rows = observation.get("preFaultResults")
        fault_rows = observation.get("faultResults")
        post_rows = observation.get("postFaultResults")
        if (not isinstance(pre_rows, list) or len(pre_rows) != 2
                or not isinstance(fault_rows, list) or len(fault_rows) != 3
                or not isinstance(post_rows, list) or len(post_rows) != 2
                or observation.get("publishResults") != [*pre_rows, *fault_rows, *post_rows]):
            raise ValueError(f"cancellation-backpressure: v{version} A1 requires 2 pre-fault, 3 fault, and 2 post-fault publishes")
        all_ids = [row["id"] for row in observation["publishResults"]] + [observation["cancelledMessageId"]]
        if len(set(all_ids)) != len(all_ids):
            raise ValueError(f"cancellation-backpressure: duplicate publication IDs in v{version} A1 matrix")
        pre_indexes = [publish_index(row["id"]) for row in pre_rows]
        fault_indexes = [publish_index(row["id"]) for row in fault_rows]
        post_indexes = [publish_index(row["id"]) for row in post_rows]
        cancel_index = publish_index(observation["cancelledMessageId"])
        for idx in (*pre_indexes, *fault_indexes, *post_indexes):
            if not BACKPRESSURE_TOPIC_PATTERN.search(str(commands[idx]["argv"][-1])):
                raise ValueError(f"cancellation-backpressure: v{version} A1 publication must target qualification.backpressure")
        publications = [*observation["publishResults"], {"id": observation["cancelledMessageId"], "status": commands[cancel_index]["httpStatus"]}]
        cancellation = commands[cancel_index]
        elapsed = cancellation.get("elapsedSeconds")
        bound = observation.get("boundedSeconds")
        wall = wall_seconds(cancellation)
        if (any(type(value) not in (int, float) or not math.isfinite(value) or not 0 <= value <= 10 for value in (elapsed, bound, wall))
                or abs(bound - elapsed) > .25 or abs(bound - wall) > .25):
            raise ValueError("cancellation-backpressure: cancellation bound contradicts actual publication execution")
        rejected = [idx for idx in fault_indexes if pressure_rejection("kafka", commands[idx], diagnostic_version=version)]
        if observation.get("rejectedConfirmReceipts") != rejected:
            raise ValueError("cancellation-backpressure: broker rejected-confirm evidence differs")
        fault = observation.get("pressureFaultObservation")
        if version == 3:
            required_fault = {
                "applyReceipt", "describeEffectiveReceipt",
                "followerStopReceipt", "describeIsrDegradedReceipt",
                "followerStartReceipt", "removeReceipt",
                "describeRestoredReceipt", "describeIsrRecoveredReceipt",
            }
        else:
            required_fault = {"applyReceipt", "describeEffectiveReceipt", "removeReceipt", "describeRestoredReceipt"}
        if not isinstance(fault, dict) or set(fault) != required_fault:
            raise ValueError("cancellation-backpressure: missing A1 min.insync.replicas fault receipts")
        apply_idx = fault["applyReceipt"]
        desc_eff_idx = fault["describeEffectiveReceipt"]
        remove_idx = fault["removeReceipt"]
        desc_rest_idx = fault["describeRestoredReceipt"]
        command(apply_idx, "/opt/kafka/bin/kafka-configs.sh", "--alter", "--entity-type", "topics",
                "--entity-name", "qualification.backpressure", "--add-config", "min.insync.replicas=2")
        desc_eff = command(desc_eff_idx, "/opt/kafka/bin/kafka-configs.sh", "--describe", "--entity-type", "topics",
                           "--entity-name", "qualification.backpressure", "--all")
        if not kafka_min_isr_effective(desc_eff["output"]):
            raise ValueError("cancellation-backpressure: min.insync.replicas=2 was not verified effective by --describe")
        command(remove_idx, "/opt/kafka/bin/kafka-configs.sh", "--alter", "--entity-type", "topics",
                "--entity-name", "qualification.backpressure", "--delete-config", "min.insync.replicas")
        desc_rest = command(desc_rest_idx, "/opt/kafka/bin/kafka-configs.sh", "--describe", "--entity-type", "topics",
                            "--entity-name", "qualification.backpressure", "--all")
        if not kafka_min_isr_restored(desc_rest["output"]):
            raise ValueError("cancellation-backpressure: min.insync.replicas restoration was not verified by --describe")
        if version == 3:
            follower_stop_idx = fault["followerStopReceipt"]
            desc_degraded_idx = fault["describeIsrDegradedReceipt"]
            follower_start_idx = fault["followerStartReceipt"]
            desc_recovered_idx = fault["describeIsrRecoveredReceipt"]
            for idx in (follower_stop_idx, follower_start_idx):
                if type(idx) is not int or not 0 <= idx < len(commands):
                    raise ValueError("cancellation-backpressure: missing follower stop/start receipt")
            stop_cmd = commands[follower_stop_idx]
            start_cmd = commands[follower_start_idx]
            stop_argv = stop_cmd.get("argv")
            start_argv = start_cmd.get("argv")
            if (not isinstance(stop_argv, list) or len(stop_argv) != 3 or stop_argv[:2] != ["docker", "stop"]
                    or stop_cmd.get("exitCode") != 0 or not isinstance(stop_argv[2], str) or not SHA.fullmatch(stop_argv[2])):
                raise ValueError("cancellation-backpressure: invalid follower broker stop receipt")
            follower_cid = stop_argv[2]
            if follower_cid == target[2]:
                raise ValueError("cancellation-backpressure: follower broker stop targeted the primary broker")
            if directory is not None:
                try:
                    kafka_id = json.loads(safe_file(directory, "kafka/image-identity.json").read_text())
                except json.JSONDecodeError as error:
                    raise ValueError("cancellation-backpressure: malformed kafka/image-identity.json") from error
                follower_info = kafka_id.get("follower") if isinstance(kafka_id, dict) else None
                expected_follower = follower_info.get("containerId") if isinstance(follower_info, dict) else None
                if expected_follower != follower_cid:
                    raise ValueError("cancellation-backpressure: follower stop receipt differs from measured follower container")
            if not isinstance(start_argv, list) or start_argv != ["docker", "start", follower_cid] or start_cmd.get("exitCode") != 0:
                raise ValueError("cancellation-backpressure: invalid follower broker restart receipt")
            for idx in range(follower_stop_idx + 1, fault_indexes[2]):
                row_argv = commands[idx].get("argv")
                if (isinstance(row_argv, list)
                        and (row_argv[:2] in (["docker", "start"], ["docker", "restart"])
                             or row_argv[:3] in (["docker", "container", "start"], ["docker", "container", "restart"]))
                        and follower_cid in row_argv[2:]):
                    raise ValueError("cancellation-backpressure: follower broker was restarted before fault-window publishes completed")
            desc_degraded = command(desc_degraded_idx, "/opt/kafka/bin/kafka-topics.sh", "--describe", "--topic", "qualification.backpressure")
            if not kafka_isr_degraded(desc_degraded["output"]):
                raise ValueError("cancellation-backpressure: RF=2 ISR shrink to leader-only was not observed by kafka-topics.sh --describe")
            desc_recovered = command(desc_recovered_idx, "/opt/kafka/bin/kafka-topics.sh", "--describe", "--topic", "qualification.backpressure")
            if not kafka_isr_recovered(desc_recovered["output"]):
                raise ValueError("cancellation-backpressure: RF=2 ISR recovery to {1,2} was not observed by kafka-topics.sh --describe")
        states = observation["brokerStateReceipts"]
        if set(states) != {"before", "afterPublish", "afterReadback"}:
            raise ValueError("cancellation-backpressure: incomplete native offset/commit snapshots")
        latest_offsets = {}
        for phase in ("before", "afterPublish", "afterReadback"):
            indexes = states[phase]
            if len(indexes) != 3:
                raise ValueError("cancellation-backpressure: incomplete native offset/commit snapshots")
            offsets = []
            for index, when in zip(indexes[:2], ("earliest", "latest")):
                snapshot = command(index, "/opt/kafka/bin/kafka-get-offsets.sh", "--topic", "qualification.backpressure", "--time", when)
                lines = snapshot["output"].splitlines()
                if not lines or any(not re.fullmatch(r"qualification[.]backpressure:[0-9]+:[0-9]+", line) for line in lines):
                    raise ValueError("cancellation-backpressure: invalid or empty native topic/partition offsets")
                values = {int(line.split(':')[1]): int(line.split(':')[2]) for line in lines}
                if len(values) != len(lines):
                    raise ValueError("cancellation-backpressure: duplicate native partition offsets")
                offsets.append(values)
            if set(offsets[0]) != {0} or set(offsets[1]) != {0} or any(offsets[1][partition] < value for partition, value in offsets[0].items()):
                raise ValueError("cancellation-backpressure: contradictory native partition offsets")
            latest_offsets[phase] = offsets[1][0]
            group = command(indexes[2], "/opt/kafka/bin/kafka-consumer-groups.sh", "--describe", "--group", "qualification-consumer", successful=False)
            if observation.get("consumerGroupStates", {}).get(phase) is not kafka_group_available(group):
                raise ValueError("cancellation-backpressure: unavailable consumer-group state is not distinguished")
        if (latest_offsets["before"] < 2
                or latest_offsets["afterPublish"] < latest_offsets["before"] + 2
                or latest_offsets["afterReadback"] < latest_offsets["afterPublish"]):
            raise ValueError("cancellation-backpressure: native partition latest offsets did not advance across baseline and recovery controls")
        pause_idxs = [
            idx for idx in range(max(states["afterPublish"]) + 1, cancel_index)
            if commands[idx].get("argv") == ["docker", "pause", target[2]] and commands[idx].get("exitCode") == 0
        ]
        unpause_idxs = [
            idx for idx in range(cancel_index + 1, min(states["afterReadback"]))
            if commands[idx].get("argv") == ["docker", "unpause", target[2]] and commands[idx].get("exitCode") == 0
        ]
        if not pause_idxs or not unpause_idxs:
            raise ValueError("cancellation-backpressure: missing docker pause/unpause receipts bracketing cancelled publish")
        if version == 3:
            ordered = (
                pre_indexes[0] < pre_indexes[1] < min(states["before"])
                and max(states["before"]) < apply_idx < desc_eff_idx < follower_stop_idx < desc_degraded_idx
                and desc_degraded_idx < fault_indexes[0] < fault_indexes[1] < fault_indexes[2]
                and fault_indexes[2] < follower_start_idx < remove_idx < desc_rest_idx < desc_recovered_idx
                and desc_recovered_idx < post_indexes[0] < post_indexes[1] < min(states["afterPublish"])
                and max(states["afterPublish"]) < pause_idxs[-1] < cancel_index < unpause_idxs[0] < min(states["afterReadback"])
                and max(states["afterReadback"]) < readback["commandReceipt"]
            )
        else:
            ordered = (
                pre_indexes[0] < pre_indexes[1] < min(states["before"])
                and max(states["before"]) < apply_idx < desc_eff_idx < fault_indexes[0] < fault_indexes[1] < fault_indexes[2]
                and fault_indexes[2] < remove_idx < desc_rest_idx < post_indexes[0] < post_indexes[1] < min(states["afterPublish"])
                and max(states["afterPublish"]) < pause_idxs[-1] < cancel_index < unpause_idxs[0] < min(states["afterReadback"])
                and max(states["afterReadback"]) < readback["commandReceipt"]
            )
        if not ordered:
            raise ValueError("cancellation-backpressure: A1 command/snapshot ordering invariant violated")
    else:
        publications = [*observation["publishResults"], {"id": observation["cancelledMessageId"], "status": commands[publish_index(observation["cancelledMessageId"])]["httpStatus"]}]
        cancellation = commands[publish_index(observation["cancelledMessageId"])]
        elapsed = cancellation.get("elapsedSeconds")
        bound = observation.get("boundedSeconds")
        wall = (datetime.fromisoformat(cancellation["endedUtc"]) - datetime.fromisoformat(cancellation["startedUtc"])).total_seconds()
        if (any(type(value) not in (int, float) or not math.isfinite(value) or not 0 <= value <= 10 for value in (elapsed, bound, wall))
                or abs(bound - elapsed) > .25 or abs(bound - wall) > .25):
            raise ValueError("cancellation-backpressure: cancellation bound contradicts actual publication execution")
        rejected = [publish_index(row["id"]) for row in observation["publishResults"] if pressure_rejection(broker, commands[publish_index(row["id"])])]
        if observation.get("rejectedConfirmReceipts") != rejected:
            raise ValueError("cancellation-backpressure: broker rejected-confirm evidence differs")
        if broker == "rabbitmq":
            evidence = observation["policyObservation"]
            policy = command(evidence["policyReceipt"], "rabbitmqctl", "set_policy", PRESSURE_POLICY, PRESSURE_PATTERN, "--apply-to", "queues")
            position = policy["argv"].index(PRESSURE_PATTERN) + 1
            queue = command(evidence["queueReceipt"], "rabbitmqctl", "list_queues", "name", "policy", "effective_policy_definition", "--formatter=json")
            if (json.loads(policy["argv"][position]) != PRESSURE_DEFINITION or not rabbitmq_pressure_effective(queue["output"])
                    or not evidence["policyReceipt"] < evidence["queueReceipt"] < publish_index(publications[0]["id"])):
                raise ValueError("cancellation-backpressure: exact queue policy was not observed before pressure")
        else:
            states = observation["brokerStateReceipts"]
            if set(states) != {"before", "afterPublish", "afterReadback"}:
                raise ValueError("cancellation-backpressure: incomplete native offset/commit snapshots")
            for phase in ("before", "afterPublish", "afterReadback"):
                indexes = states[phase]
                if len(indexes) != 3:
                    raise ValueError("cancellation-backpressure: incomplete native offset/commit snapshots")
                offsets = []
                for index, when in zip(indexes[:2], ("earliest", "latest")):
                    snapshot = command(index, "/opt/kafka/bin/kafka-get-offsets.sh", "--topic", "qualification.backpressure", "--time", when)
                    lines = snapshot["output"].splitlines()
                    if not lines or any(not re.fullmatch(r"qualification[.]backpressure:[0-9]+:[0-9]+", line) for line in lines):
                        raise ValueError("cancellation-backpressure: invalid or empty native topic/partition offsets")
                    values = {int(line.split(':')[1]): int(line.split(':')[2]) for line in lines}
                    if len(values) != len(lines): raise ValueError("cancellation-backpressure: duplicate native partition offsets")
                    offsets.append(values)
                if set(offsets[0]) != {0} or set(offsets[1]) != {0} or any(offsets[1][partition] < value for partition, value in offsets[0].items()):
                    raise ValueError("cancellation-backpressure: contradictory native partition offsets")
                group = command(indexes[2], "/opt/kafka/bin/kafka-consumer-groups.sh", "--describe", "--group", "qualification-consumer", successful=False)
                if observation.get("consumerGroupStates", {}).get(phase) is not kafka_group_available(group):
                    raise ValueError("cancellation-backpressure: unavailable consumer-group state is not distinguished")
            if not (max(states["before"]) < publish_index(publications[0]["id"])
                    and publish_index(publications[-2]["id"]) < min(states["afterPublish"])
                    and max(states["afterPublish"]) < publish_index(publications[-1]["id"]) < min(states["afterReadback"])):
                raise ValueError("cancellation-backpressure: native snapshots do not bracket publications")
    for row in publications:
        if commands[publish_index(row["id"])]["httpStatus"] != row["status"]:
            raise ValueError(f"{scenario}: reconciliation status contradicts HTTP publication")
    if observation.get("boundedObservationOnly") is not True or observation.get("publicationReconciliation") != reconcile_publications(publications, readback):
        raise ValueError(f"{scenario}: exact-ID reconciliation contradicts bounded persisted readback")


def validate_candidate_custody(identities: dict, commands: list) -> None:
    """Bind accepted custody to observed allocation, socket and every Docker call."""
    custody = identities.get("dockerCustody", {})
    operations = [(index, row) for index, row in enumerate(commands)
                  if row.get("argv", [""])[0] == "docker" and row["argv"][1:3] != ["context", "inspect"]
                  and row["argv"][-3:] != ["info", "--format", "{{.ID}}"]]
    if not identities.get("preflightPassed") and not operations:
        return  # rejected infrastructure has no resource operations or accepted custody
    if (custody.get("exclusive") is not True or not custody.get("workerId") or not custody.get("daemonId")
            or not custody.get("endpoint", "").startswith("unix:///")
            or not isinstance(custody.get("socketIdentity"), list) or len(custody["socketIdentity"]) != 2):
        raise ValueError("execution-identities: exclusive daemon custody is absent")
    admissions = [(index, row) for index, row in enumerate(commands) if row.get("argv") == ["WORKER", "exclusive-allocation"]]
    if len(admissions) != 1:
        raise ValueError("custody: missing observed exclusive worker allocation")
    admission_index, admission = admissions[0]
    if admission.get("leaseLocked") is not True or json.loads(admission["output"]) != custody:
        raise ValueError("custody: unrelated worker allocation")
    def daemon(index):
        if not isinstance(index, int) or not 0 <= index < len(commands):
            raise ValueError("custody: missing observed daemon binding")
        row = commands[index]
        if (row.get("argv") != ["docker", "--host", custody["endpoint"], "info", "--format", "{{.ID}}"]
                or row.get("exitCode") != 0 or row.get("output", "").strip() != custody["daemonId"]
                or row.get("socketIdentity") != custody["socketIdentity"]):
            raise ValueError("custody: unrelated socket/endpoint/daemon observation")
        return index
    if daemon(admission.get("daemonObservation")) >= admission_index:
        raise ValueError("custody: allocation precedes daemon observation")
    for index, row in operations:
        if (row.get("dockerCustody") != custody or row.get("workerAdmission") != admission_index
                or row.get("executedArgv") != ["docker", "--host", custody["endpoint"], *row["argv"][1:]]
                or not admission_index < daemon(row.get("daemonObservation")) < index):
            raise ValueError("custody: Docker operation lacks accepted observed custody")


def validate_inventory(snapshot, phase, identities, commands):
    """Bind every kind, including empty lists, to its own complete observations."""
    index = identities.get('workspaceInventories', {}).get(phase)
    if not isinstance(index, int) or not 0 <= index < len(commands):
        raise ValueError('cleanup: complete inventory observation is absent')
    receipt = commands[index]
    if receipt.get('argv') != ['WORKSPACE', 'inventory', phase] or receipt.get('exitCode') != 0 or json.loads(receipt['output']) != snapshot:
        raise ValueError('cleanup: complete inventory contradicts snapshot')
    observations = receipt.get('resourceObservations', {})
    if set(observations) != {'container', 'network', 'volume'}:
        raise ValueError('cleanup: inventory resource denominator is incomplete')
    bound = {}
    lower = identities.get('workspaceInventories', {}).get('before', -1) if phase == 'after' else -1
    for kind, listing in (('container', ['ps', '-aq', '--no-trunc']), ('network', ['network', 'ls', '-q', '--no-trunc']), ('volume', ['volume', 'ls', '-q'])):
        row = observations[kind]
        ref = row.get('listingReceipt')
        if not isinstance(ref, int) or not max(lower + 1, 0) <= ref < index:
            raise ValueError('cleanup: inventory listing command is absent')
        command = commands[ref]
        if command.get('argv') != ['docker', *listing] or command.get('exitCode') != 0:
            raise ValueError('cleanup: unrelated inventory listing command')
        names = command['output'].split()
        if len(set(names)) != len(names): raise ValueError('cleanup: duplicate inventory resource')
        inspect = row.get('inspectionReceipt')
        if not names:
            if inspect is not None: raise ValueError('cleanup: empty inventory has contradictory inspection')
            continue
        if not isinstance(inspect, int) or not ref < inspect < index:
            raise ValueError('cleanup: inventory inspection command is absent')
        command = commands[inspect]
        if command.get('argv') != ['docker', 'inspect', '--type', kind, *names] or command.get('exitCode') != 0:
            raise ValueError('cleanup: unrelated inventory inspection command')
        values = json.loads(command['output'])
        if not isinstance(values, dict) or set(values) != {kind + ':' + name for name in names} or any(not SHA.fullmatch(value) for value in values.values()):
            raise ValueError('cleanup: incomplete inventory specification hashes')
        bound.update(values)
    if bound != snapshot:
        raise ValueError('cleanup: complete inventory specification hashes contradict snapshot')
    return index


def validate_control_observations(identities, profile, commands, executed):
    """Require an observed extraction, measured file and native launch chain."""
    from dapr_runtime_qualification import image_reference
    endpoints = {}
    for name, identity in identities.get('controlPlane', {}).items():
        def command(field):
            index = identity.get(field)
            if not isinstance(index, int) or not 0 <= index < len(commands):
                raise ValueError('controlPlane: missing ' + field + ' command binding')
            row = commands[index]
            if row.get('exitCode') != 0: raise ValueError('controlPlane: unsuccessful identity observation')
            return index, row
        created, creation = command('creationReceipt')
        copied, extraction = command('extractionReceipt')
        measured, measurement = command('hashReceipt')
        if (creation['argv'][:2] != ['docker', 'create'] or image_reference(profile, name) not in creation['argv']
                or extraction['argv'][:2] != ['docker', 'cp'] or not extraction['argv'][2].endswith(':/' + name)
                or not SHA.fullmatch(creation.get('output', '').strip())
                or extraction['argv'][2] != creation['output'].strip() + ':/' + name
                or measurement['argv'] != ['SHA256', extraction['argv'][3]] or measurement.get('output') != identity['binarySha256']
                or not created < copied < measured):
            raise ValueError('controlPlane: extraction/hash command chain differs')
        if identity.get('launchReceipt') is not None or executed:
            launched, launch = command('launchReceipt')
            if (launch.get('event') != 'native-launch' or launch.get('processId', 0) <= 0
                    or launch['argv'][0] != measurement['argv'][1] or launched <= measured):
                raise ValueError('controlPlane: native launch differs from measured executable')
            argv = launch['argv']
            if argv.count('--port') != 1 or argv.index('--port') + 1 >= len(argv):
                raise ValueError('controlPlane: observed native port is absent')
            port = argv[argv.index('--port') + 1]
            if not re.fullmatch(r'[0-9]+', port) or not 1 <= int(port) <= 65535:
                raise ValueError('controlPlane: invalid native port')
            endpoints[name] = '127.0.0.1:' + port
    if executed:
        sidecars = [row for row in commands if '--app-id' in row['argv'] or '--resources-path' in row['argv']]
        if not sidecars: raise ValueError('controlPlane: selected sidecar launch observations are absent')
        for sidecar in sidecars:
            for name, flag in (('placement', '--placement-host-address'), ('scheduler', '--scheduler-host-address')):
                argv = sidecar['argv']
                if argv.count(flag) != 1 or argv.index(flag) + 1 >= len(argv) or argv[argv.index(flag) + 1] != endpoints.get(name):
                    raise ValueError('controlPlane: selected sidecar endpoint differs from measured ' + name)


def validate_historical_effective_inputs(directory: Path) -> None:
    """Reject relabelled Platform settings while retaining established historical renders."""
    resiliency = {"apiVersion": "dapr.io/v1alpha1", "kind": "Resiliency", "metadata": {"name": "qualification"}, "spec": {"policies": {"retries": {"bounded": {"policy": "constant", "duration": "200ms", "maxRetries": 2}}, "timeouts": {"bounded": "3s"}}, "targets": {"components": {"pubsub": {"inbound": {"retry": "bounded", "timeout": "bounded"}, "outbound": {"retry": "bounded", "timeout": "bounded"}}}}}}
    if any(path.is_file() for broker in BROKERS for path in (directory / broker / "effective-inputs").rglob("*")):
        raise ValueError("packet: historical interpretation contains Platform effective inputs")
    for broker in BROKERS:
        source = safe_file(directory, "inputs/deploy/dapr/qualification/" + broker + ".yaml").read_bytes()
        variants = {source, source.replace(("name: qualification-" + broker + ",").encode(), b"name: qualification-absent,")}
        if broker == "kafka":
            variants |= {value.replace(b"value: qualification-consumer}", b"value: qualification-replay}") for value in list(variants)}
        for path in (directory / broker / "loaded-inputs").rglob("pubsub.yaml"):
            if path.read_bytes() not in variants:
                raise ValueError("packet: historical interpretation contains tuned loaded component bytes")
        for path in (directory / broker / "loaded-inputs").rglob("resiliency.yaml"):
            if json.loads(path.read_text()) != resiliency:
                raise ValueError("packet: historical interpretation contains tuned loaded resiliency")


def validate_packet(directory: Path, *, allow_failures: bool = False, require_authority: bool = False, platform_config: Path | None = None) -> dict:
    packet = json.loads(safe_file(directory, "packet.json").read_text())
    if packet.get("schemaVersion") not in (1, 2, 3) or packet.get("productionEligible") is not False or packet.get("selectedBroker") is not None:
        raise ValueError("packet: unsupported schema or fabricated production authority")
    artifacts = packet["artifacts"]
    if not artifacts:
        raise ValueError("artifacts: empty inventory")
    for name, expected in artifacts.items():
        if not SHA.fullmatch(expected) or digest(safe_file(directory, name)) != expected:
            raise ValueError(f"artifacts.{name}: retained-byte hash mismatch")
    actual_files = {str(x.relative_to(directory)) for x in directory.rglob("*") if x.is_file() and x != directory / "packet.json"}
    if actual_files != set(artifacts):
        raise ValueError("artifacts: unlisted or missing retained files")
    from dapr_runtime_qualification import (LEGACY_PROFILE, CANDIDATE_PROFILE, KAFKA_ONLY_1192_PROFILES,
        PLATFORM_PROFILES, PLATFORM_1192_PROFILE, candidate_evidence, capture_tools, control_binary_sha,
        execution_tools, image_reference, load_profile, profile_brokers, profile_diagnostic_version,
        profile_path, source_input)
    selected_profile = packet.get("profile", LEGACY_PROFILE)
    if selected_profile not in (LEGACY_PROFILE, CANDIDATE_PROFILE, *PLATFORM_PROFILES):
        raise ValueError("packet: unsupported selected profile")
    _, profile = load_profile(safe_file(directory, "inputs/" + selected_profile), directory / "inputs")
    if selected_profile != profile_path(profile):
        raise ValueError("packet: selected profile does not match loaded runtime tuple")
    platform = selected_profile in PLATFORM_PROFILES
    candidate = candidate_evidence(profile)
    expected_brokers = profile_brokers(profile)
    expected_diag_version = profile_diagnostic_version(profile)
    if selected_profile in (PLATFORM_1192_PROFILE, *KAFKA_ONLY_1192_PROFILES) and set(packet["brokers"]) != set(expected_brokers):
        raise ValueError(f"brokers: unexpected or missing broker in the {len(expected_brokers) * len(SCENARIOS)}-vector matrix")
    if selected_profile in KAFKA_ONLY_1192_PROFILES:
        if any("rabbitmq" in name.lower() for name in artifacts):
            raise ValueError("brokers: kafka-only packet cannot contain rabbitmq artifacts")
        expected_inputs = {"inputs/" + selected_profile, *("inputs/" + name for name in profile["inputs"])}
        actual_inputs = {name for name in artifacts if name.startswith("inputs/")}
        if actual_inputs != expected_inputs:
            raise ValueError("inputs: kafka-only packet contains unlisted or missing retained inputs")
    if platform != (packet.get("schemaVersion") == 3):
        raise ValueError("packet: platform configuration requires its explicit profile and schema 3")
    if not platform and (platform_config is not None or any(name.startswith('platform-configuration/') for name in artifacts)):
        raise ValueError("packet: historical profiles cannot contain Platform configuration")
    if candidate and packet.get("schemaVersion") != (3 if platform else 2):
        raise ValueError("candidate packets require schema 2; Platform configuration requires schema 3")
    for name, expected in profile["inputs"].items():
        if artifacts.get("inputs/" + name) != expected:
            raise ValueError(f"inputs.{name}: not bound by packet")
    identities = json.loads(safe_file(directory, "execution-identities.json").read_text())
    if identities.get("stage") != profile["executionStage"] or identities.get("targetProof") is not False:
        raise ValueError("execution-identities: local execution is not production-path proof")
    if identities.get("preflightPassed"):
        for key, expected in (("daprdSha256", profile["runtime"]["binarySha256"]), ("cliSha256", profile["runtime"]["cliSha256"])):
            if identities.get(key) != expected:
                raise ValueError(f"execution-identities.{key}: wrong loaded binary")
    commands = json.loads(safe_file(directory, "commands.json").read_text())
    if not commands:
        raise ValueError("commands: no execution receipts")
    if not platform and (any("inputs/" + path in artifacts for path in PLATFORM_PROFILES) or any(
            row.get("argv", [])[:2] == ["CONFIGURATION", "render"] for row in commands)):
        raise ValueError("packet: historical profile contains Platform capture identity or render receipts")
    if platform and any("inputs/" + path in artifacts for path in PLATFORM_PROFILES if path != selected_profile):
        raise ValueError("packet: mixed Platform capture identities")
    if not platform:
        validate_historical_effective_inputs(directory)
    for receipt in commands:
        if not receipt.get("argv") or not isinstance(receipt.get("exitCode"), int):
            raise ValueError("commands: missing argv or exit code")
        if datetime.fromisoformat(receipt["endedUtc"]) < datetime.fromisoformat(receipt["startedUtc"]):
            raise ValueError("commands: inverted execution window")
    for name, identity in identities.get("controlPlane", {}).items():
        if name not in ("placement", "scheduler") or identity.get("image") != image_reference(profile, name) or not SHA.fullmatch(identity.get("binarySha256", "")):
            raise ValueError(f"controlPlane.{name}: wrong control-plane identity")
        if candidate and identity.get("binarySha256") != control_binary_sha(profile, name):
            raise ValueError("controlPlane: official executable identity mismatch")
    if candidate:
        executed = any(not json.loads(safe_file(directory, row["observation"]).read_text()).get("blockedBy")
                       for outcomes in packet["brokers"].values() for row in outcomes.values())
        if executed and set(identities.get("controlPlane", {})) != {"placement", "scheduler"}:
            raise ValueError("controlPlane: executed candidate requires placement and scheduler observations")
        validate_candidate_custody(identities, commands)
        validate_control_observations(identities, profile, commands, executed)
        if platform:
            from dapr_platform_broker_configuration import validate_configuration_packet
            executed_brokers = {broker for broker, outcomes in packet["brokers"].items()
                                if any(not json.loads(safe_file(directory, row["observation"]).read_text()).get("blockedBy")
                                       for row in outcomes.values())}
            validate_configuration_packet(directory, platform_config, commands, executed_brokers, profile)
    # Metadata are captured from the actual live sidecar. Source templates alone
    # do not establish which component was loaded, even if all hashes are valid.
    for broker in expected_brokers:
        metadata_files = list((directory / broker / "metadata").glob("*.json"))
        roles = set()
        for metadata_file in metadata_files:
            metadata = json.loads(metadata_file.read_text())
            role = metadata.get("id")
            roles.add(role)
            if metadata.get("runtimeVersion") != profile["runtime"]["version"]:
                raise ValueError(f"{broker}: wrong loaded runtimeVersion")
            if role != "qualification-forbidden":
                component = {"name": "pubsub", "type": "pubsub." + broker, "version": "v1"}
                if not any(all(row.get(k) == v for k, v in component.items()) for row in metadata.get("components", [])):
                    raise ValueError(f"{broker}: wrong loaded pubsub component")
            if not any(receipt.get("httpStatus") == 200 and receipt.get("argv", [""])[-1].endswith("/v1.0/metadata") and receipt.get("output") and json.loads(receipt["output"]) == metadata for receipt in commands if receipt.get("argv", [""])[0] == "HTTP"):
                raise ValueError(f"{broker}: loaded metadata lacks HTTP command binding")
        if any(outcome.get("result") == "PASS" for outcome in packet["brokers"].get(broker, {}).values()) and not {"qualification-consumer", "qualification-publisher"}.issubset(roles):
            raise ValueError(f"{broker}: PASS without loaded sidecar metadata")
    failures = []
    for broker in expected_brokers:
        outcomes = packet["brokers"].get(broker, {})
        if set(outcomes) != set(SCENARIOS):
            raise ValueError(f"brokers.{broker}: incomplete scenario matrix")
        for scenario, outcome in outcomes.items():
            observation = json.loads(safe_file(directory, outcome["observation"]).read_text())
            readback = json.loads(safe_file(directory, outcome["applicationReadback"]).read_text())
            diagnostic = json.loads(safe_file(directory, outcome["brokerDiagnostics"]).read_text())
            if observation.get("scenario") != scenario or observation.get("broker") != broker:
                raise ValueError(f"{broker}/{scenario}: wrong observation identity")
            if not readback or not diagnostic or outcome["applicationReadback"] == outcome["brokerDiagnostics"]:
                raise ValueError(f"{broker}/{scenario}: independent readback/diagnostics missing")
            validate_observations(scenario, observation, readback, diagnostic, commands,
                                  require_diagnostics=candidate, expected_version=expected_diag_version,
                                  directory=directory)
            passed = evaluate(scenario, observation)
            if outcome["result"] != ("PASS" if passed else "FAIL"):
                raise ValueError(f"{broker}/{scenario}: false result")
            if passed and (readback.get("blockedBy") or diagnostic.get("blockedBy") or not identities.get("preflightPassed")):
                raise ValueError(f"{broker}/{scenario}: PASS without executed evidence")
            if passed and readback.get("kind") != "persisted-application-http-readback":
                raise ValueError(f"{broker}/{scenario}: application readback is not persisted HTTP evidence")
            if passed and diagnostic.get("kind") != "broker-administration-diagnostic":
                raise ValueError(f"{broker}/{scenario}: missing separate broker diagnostics")
            if not passed:
                failures.append(f"{broker}/{scenario}")
    cleanup = json.loads(safe_file(directory, "cleanup.json").read_text())
    before = json.loads(safe_file(directory, "workspace-before.json").read_text())
    after = json.loads(safe_file(directory, "workspace-after.json").read_text())
    if any(after.get(key) != value for key, value in before.items()):
        raise ValueError("cleanup: unrelated container specifications changed")
    if candidate and identities.get('dockerCustody'):
        before_index = validate_inventory(before, 'before', identities, commands)
        after_index = validate_inventory(after, 'after', identities, commands)
        if before_index >= after_index: raise ValueError('cleanup: before/after inventories are not independent observations')
        for row in commands:
            if row.get('exitCode') == 0 and row['argv'][:2] in (['docker', 'create'], ['docker', 'run']):
                identity = row.get('output', '').strip()
                if SHA.fullmatch(identity) and 'container:' + identity in after:
                    raise ValueError('cleanup: successfully created owned container remains in final inventory')
            if row.get('exitCode') == 0 and row['argv'][:3] == ['docker', 'network', 'create']:
                identity = row.get('output', '').strip()
                if SHA.fullmatch(identity) and 'network:' + identity in after:
                    raise ValueError('cleanup: successfully created owned network remains in final inventory')
    for snapshot in (before, after):
        if packet.get("schemaVersion") == 1:
            if snapshot and not any(receipt.get("argv", [])[:2] == ["docker", "inspect"] and receipt.get("output") == json.dumps(snapshot, sort_keys=True) for receipt in commands):
                raise ValueError("cleanup: specification hashes lack command receipt binding")
            continue
        bound = {}
        for receipt in commands:
            if receipt.get("argv", [])[:2] == ["docker", "inspect"]:
                try:
                    output = json.loads(receipt.get("output", ""))
                    if isinstance(output, dict): bound.update(output)
                except json.JSONDecodeError:
                    pass
        if any(bound.get(key) != value for key, value in snapshot.items()):
            raise ValueError("cleanup: specification hashes lack command receipt binding")
    if cleanup.get("ownedResourcesRemaining") != [] or cleanup.get("unrelatedContainersUnchanged") is not True:
        raise ValueError("cleanup: remaining owned resources or changed unrelated containers")
    if packet.get("schemaVersion") in (2, 3):
        if candidate:
            if cleanup.get('privateMaterialRemoved') is not True:
                raise ValueError('cleanup: selected private material removal is incomplete')
            owning_root = Path(__file__).resolve().parents[1]
            trusted_profile = json.loads((owning_root / selected_profile).read_text())
            for path, expected in trusted_profile['inputs'].items():
                trusted = digest(source_input(profile, owning_root, path, expected))
                if profile['inputs'].get(path) != trusted or trusted != expected:
                    raise ValueError('inputs: complete source binding mismatch with trusted owning checkout')
            actual_tools = {name.removeprefix('execution-tools/'): value for name, value in artifacts.items()
                            if name.startswith('execution-tools/')}
            original_tools = execution_tools(trusted_profile)
            if actual_tools != original_tools and (selected_profile in KAFKA_ONLY_1192_PROFILES
                                                   or actual_tools != capture_tools(owning_root)):
                raise ValueError('execution-tools: capture source binding mismatch with trusted owning checkout')
        custody = identities.get("dockerCustody", {})
        if identities.get("preflightPassed") and (custody.get("exclusive") is not True or not custody.get("daemonId") or not custody.get("endpoint", "").startswith("unix:///")):
            raise ValueError("execution-identities: exclusive daemon custody is absent")
        if cleanup.get("complete") is not True:
            raise ValueError("cleanup: incomplete baseline comparison or owned cleanup")
        if selected_profile in (PLATFORM_1192_PROFILE, *KAFKA_ONLY_1192_PROFILES) and cleanup.get("errors") != []:
            raise ValueError("cleanup: complete result requires an empty error inventory")
    if require_authority:
        raise ValueError(
            "production eligibility FAIL: adopted-AD-26 PR/CI/maintainer promotion, "
            "Story 4.16 append/conflict-protection proof, Story 7.22 restore posture, "
            "Platform Phase B staging/Kubernetes rehearsal, and Story 3.19 publication/profile binding "
            "are absent; this lane never issues authority"
        )
    if failures and not allow_failures:
        raise ValueError("technical qualification FAIL: " + ", ".join(failures))
    return {"integrity": "PASS", "technicalQualification": "FAIL" if failures else "PASS", "failedScenarios": failures, "productionEligibility": "FAIL", "selectedBroker": None}
