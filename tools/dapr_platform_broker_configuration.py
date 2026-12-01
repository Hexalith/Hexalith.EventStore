"""Bounded Platform experiments and independent effective-input checks (stdlib only).

The caller supplies the same separate configuration to capture and verification.
Its declared revision/path are provenance, never authenticated owner acceptance.
"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path, PurePosixPath
import re

CONFIGURATION_PATH = "platform-configuration/configuration.json"
PROVENANCE_PATH = "platform-configuration/provenance.json"
RENDERED_PATH = "platform-configuration/rendered-inputs.json"
BOUNDS = {
    "rabbitmq": {"reconnectWaitSeconds": (1, 2, 3), "outboundTimeoutMilliseconds": (250, 500, 1000, 2000, 3000)},
    "kafka": {"consumeRetryIntervalMilliseconds": (100, 200, 500, 1000), "group.initial.rebalance.delay.ms": (0, 100, 500, 1000)},
}
DEFAULTS = {"rabbitmq": {"reconnectWaitSeconds": 1, "outboundTimeoutMilliseconds": 3000},
            "kafka": {"consumeRetryIntervalMilliseconds": 1000, "group.initial.rebalance.delay.ms": 0}}
KAFKA_STARTUP = "/opt/kafka/bin/kafka-storage.sh format --ignore-formatted --cluster-id MkU3OEVBNTcwNTJENDM2Qk --config /work/kafka.properties && exec /opt/kafka/bin/kafka-server-start.sh /work/kafka.properties"
KAFKA_FOLLOWER_STARTUP = "/opt/kafka/bin/kafka-storage.sh format --ignore-formatted --cluster-id MkU3OEVBNTcwNTJENDM2Qk --config /work/kafka-2.properties && exec /opt/kafka/bin/kafka-server-start.sh /work/kafka-2.properties"
ROLES = ("qualification-publisher", "qualification-consumer", "qualification-forbidden")
SIDECAR_FIELDS = ("--app-id", "--resources-path", "--config")
KAFKA_TOOL = re.compile(r"/opt/kafka/bin/kafka-[a-z]+(?:-[a-z]+)*[.]sh")
CONTAINER_ID = re.compile(r"[a-f0-9]{64}")


def fail(field, reason):
    """Report a schema field, never its supplied value or private content."""
    raise ValueError("platformConfig." + field + ": " + reason)


def parse_configuration(data: bytes, allowed_brokers: tuple[str, ...] | set[str] | None = None) -> dict:
    """Admit only schema 1 JSON with exact integer bounds and safe provenance."""
    brokers = tuple(BOUNDS) if allowed_brokers is None else tuple(allowed_brokers)
    if any(broker not in BOUNDS for broker in brokers):
        fail("brokers", "unsupported broker scope")

    def pairs(items):
        result = {}
        for key, value in items:
            if key in result:
                fail("keys", "duplicate key")
            result[key] = value
        return result
    try:
        if len(data) > 65536:
            fail("document", "configuration exceeds size bound")
        config = json.loads(data.decode("utf-8"), object_pairs_hook=pairs,
                            parse_constant=lambda _: fail("document", "non-finite number"))
    except (UnicodeError, json.JSONDecodeError):
        fail("document", "expected UTF-8 JSON")
    if not isinstance(config, dict):
        fail("keys", "unknown field or invalid document type")
    for broker in BOUNDS:
        if broker in config and broker not in brokers:
            fail(broker, "broker is not admitted by this profile")
    if set(config) - {"schemaVersion", "platformRevision", "platformPath", *brokers}:
        fail("keys", "unknown field or invalid document type")
    if type(config.get("schemaVersion")) is not int or config["schemaVersion"] != 1:
        fail("schemaVersion", "expected integer 1")
    if not isinstance(config.get("platformRevision"), str) or not re.fullmatch(r"[a-f0-9]{40}", config["platformRevision"]):
        fail("platformRevision", "expected full canonical Git revision")
    path = config.get("platformPath")
    if (not isinstance(path, str) or not re.fullmatch(r"[A-Za-z0-9_./-]+[.]json", path)
            or PurePosixPath(path).is_absolute() or any(part in ("", ".", "..") for part in path.split("/"))):
        fail("platformPath", "expected non-escaping relative JSON path")
    for broker in brokers:
        fields = BOUNDS[broker]
        tuning = config.get(broker, {})
        if not isinstance(tuning, dict) or set(tuning) - set(fields):
            fail(broker, "unknown field or invalid object type")
        for field, value in tuning.items():
            if type(value) is not int or value not in fields[field]:
                fail(broker + "." + field, "invalid integer or outside experiment bounds")
    return config


def load_configuration(path: Path, expected_sha256: str | None = None,
                       allowed_brokers: tuple[str, ...] | set[str] | None = None) -> tuple[bytes, dict]:
    """Reject escaping/symlink inputs before creating any output or resources."""
    path = Path(path)
    if (path.suffix != ".json" or ".." in path.parts
            or any(parent.is_symlink() for parent in (path, *path.parents)) or not path.is_file()):
        fail("file", "expected regular non-escaping JSON file")
    try:
        with path.open("rb") as stream:
            data = stream.read(65537)
    except OSError:
        fail("file", "configuration cannot be read")
    if expected_sha256 is not None and hashlib.sha256(data).hexdigest() != expected_sha256:
        fail("configuration", "bytes differ from the versioned profile binding")
    return data, parse_configuration(data, allowed_brokers=allowed_brokers)


def settings(config: dict, allowed_brokers: tuple[str, ...] | set[str] | None = None) -> dict:
    """Keep historical defaults when an optional tuning field is absent."""
    brokers = tuple(DEFAULTS) if allowed_brokers is None else tuple(allowed_brokers)
    return {broker: {**DEFAULTS[broker], **config.get(broker, {})} for broker in brokers}


def provenance(data: bytes, config: dict, allowed_brokers: tuple[str, ...] | set[str] | None = None) -> dict:
    """Bind exact bytes and declared origin without claiming owner authentication."""
    return {"schemaVersion": 1, "sha256": hashlib.sha256(data).hexdigest(),
            "platformRevision": config["platformRevision"], "platformPath": config["platformPath"],
            "authentication": "unverified-declaration", "settings": settings(config, allowed_brokers=allowed_brokers)}


def json_bytes(value):
    return (json.dumps(value, indent=2, sort_keys=True) + "\n").encode()


def component_source(source: str, broker: str, config: dict) -> str:
    """Change only the two admitted component metadata values."""
    tuning = settings(config, allowed_brokers=(broker,))[broker]
    old, new = (("name: reconnectWaitSeconds, value: \"1\"", 'name: reconnectWaitSeconds, value: "' + str(tuning["reconnectWaitSeconds"]) + '"')
                if broker == "rabbitmq" else ("name: consumeRetryInterval, value: 1s", "name: consumeRetryInterval, value: " +
                    ("1s" if tuning["consumeRetryIntervalMilliseconds"] == 1000 else str(tuning["consumeRetryIntervalMilliseconds"]) + "ms")))
    if source.count(old) != 1:
        fail("sources", "component tuning marker is missing or ambiguous")
    return source.replace(old, new)


def apply_resiliency(resiliency: dict, broker: str, config: dict) -> None:
    """Bound outbound RabbitMQ calls without changing inbound retries or bounds."""
    if broker != "rabbitmq":
        return
    milliseconds = settings(config, allowed_brokers=("rabbitmq",))["rabbitmq"]["outboundTimeoutMilliseconds"]
    if milliseconds != 3000:
        resiliency["spec"]["policies"]["timeouts"]["platformOutbound"] = str(milliseconds) + "ms"
        resiliency["spec"]["targets"]["components"]["pubsub"]["outbound"]["timeout"] = "platformOutbound"


def expected_components(root: Path, config: dict, row: dict,
                        allowed_brokers: tuple[str, ...] | set[str] | None = None) -> dict[str, bytes]:
    """Reconstruct all loaded files from trusted sources and established lab substitutions."""
    brokers = tuple(BOUNDS) if allowed_brokers is None else tuple(allowed_brokers)
    broker, role, mutation = row["broker"], row["role"], row["mutation"]
    private = Path(row["privateRoot"])
    if broker not in brokers or role not in ROLES or mutation not in (None, "missing-secret", "tls-negative"):
        fail("renderedInputs", "unlisted broker, role or mutation")
    if not private.is_absolute() or ".." in private.parts or not re.fullmatch(r"https://127[.]0[.]0[.]1:[0-9]{1,5}", row["baoUrl"]):
        fail("renderedInputs", "invalid lab substitution")
    if not 1 <= int(row["baoUrl"].rsplit(":", 1)[1]) <= 65535 or row["kafkaGroup"] not in (None, "qualification-replay"):
        fail("renderedInputs", "invalid lab port or replay group")
    base = root / "deploy/dapr/qualification"
    source = component_source((base / (broker + ".yaml")).read_text(), broker, config)
    if mutation == "missing-secret":
        source = source.replace("name: qualification-" + broker + ",", "name: qualification-absent,")
    if broker == "kafka" and row["kafkaGroup"]:
        source = source.replace("value: qualification-consumer}", "value: qualification-replay}")
    openbao = {"apiVersion": "dapr.io/v1alpha1", "kind": "Component", "metadata": {"name": "openbao"}, "spec": {"type": "secretstores.hashicorp.vault", "version": "v1", "metadata": [{"name": "vaultAddr", "value": row["baoUrl"]}, {"name": "vaultTokenMountPath", "value": str(private / "bao.token")}, {"name": "caCert", "value": str(private / "ca.crt")}, {"name": "skipVerify", "value": "false"}, {"name": "vaultKVPrefix", "value": "dapr"}, {"name": "vaultValueType", "value": "map"}]}, "scopes": ["qualification-publisher", "qualification-consumer"]}
    if mutation == "tls-negative":
        openbao["spec"]["metadata"].append({"name": "tlsServerName", "value": "wrong-host.invalid"})
    result = {"pubsub.yaml": source.encode(), "openbao.yaml": json_bytes(openbao)}
    for index, subscription in enumerate((base / "subscriptions.yaml").read_text().split("\n---\n")):
        result[f"subscription-{index}.yaml"] = subscription.encode()
    result["config.yaml"] = json_bytes({"apiVersion": "dapr.io/v1alpha1", "kind": "Configuration", "metadata": {"name": "qualification"}, "spec": {"secrets": {"scopes": [{"storeName": "openbao", "defaultAccess": "deny", "allowedSecrets": ["qualification-" + broker]}]}}})
    if role == "qualification-consumer":
        result["state.yaml"] = json_bytes({"apiVersion": "dapr.io/v1alpha1", "kind": "Component", "metadata": {"name": "qualification-state"}, "spec": {"type": "state.sqlite", "version": "v1", "metadata": [{"name": "connectionString", "value": str(private / (broker + "-effects.sqlite"))}]}, "scopes": ["qualification-consumer"]})
    resiliency = {"apiVersion": "dapr.io/v1alpha1", "kind": "Resiliency", "metadata": {"name": "qualification"}, "spec": {"policies": {"retries": {"bounded": {"policy": "constant", "duration": "200ms", "maxRetries": 2}}, "timeouts": {"bounded": "3s"}}, "targets": {"components": {"pubsub": {"inbound": {"retry": "bounded", "timeout": "bounded"}, "outbound": {"retry": "bounded", "timeout": "bounded"}}}}}}
    apply_resiliency(resiliency, broker, config)
    result["resiliency.yaml"] = json_bytes(resiliency)
    return result


def kafka_settings(broker_port, controller_port, config, pem):
    """Preserve broker TLS, ACL, durability and pressure settings beside one admitted knob."""
    for value in (broker_port, controller_port):
        if type(value) is not int or not 1 <= value <= 65535:
            fail("renderedInputs", "invalid lab port")
    return {"process.roles": "broker,controller", "node.id": "1", "controller.quorum.voters": f"1@127.0.0.1:{controller_port}", "controller.listener.names": "CONTROLLER", "listeners": f"SSL://0.0.0.0:{broker_port},CONTROLLER://127.0.0.1:{controller_port}", "advertised.listeners": f"SSL://127.0.0.1:{broker_port}", "listener.security.protocol.map": "SSL:SSL,CONTROLLER:SSL", "inter.broker.listener.name": "SSL", "log.dirs": "/var/lib/kafka/data", "offsets.topic.replication.factor": "1", "transaction.state.log.replication.factor": "1", "transaction.state.log.min.isr": "1", "group.initial.rebalance.delay.ms": str(settings(config)["kafka"]["group.initial.rebalance.delay.ms"]), "auto.create.topics.enable": "false", "ssl.keystore.type": "PEM", "ssl.keystore.key": pem("server.key"), "ssl.keystore.certificate.chain": pem("server.crt"), "ssl.truststore.type": "PEM", "ssl.truststore.certificates": pem("ca.crt"), "ssl.client.auth": "required", "authorizer.class.name": "org.apache.kafka.metadata.authorizer.StandardAuthorizer", "super.users": "User:CN=localhost;User:CN=admin", "allow.everyone.if.no.acl.found": "false", "log.retention.check.interval.ms": "1000"}


def kafka_cluster_settings(node_id, broker_port, internal_port, controller_port, config, pem):
    """Two-broker KRaft Kafka 4.3.1 settings (broker+controller node 1, follower broker node 2) over mTLS."""
    if type(node_id) is not int or node_id not in (1, 2):
        fail("renderedInputs", "invalid Kafka cluster nodeId")
    for value in (broker_port, internal_port, controller_port):
        if type(value) is not int or not 1 <= value <= 65535:
            fail("renderedInputs", "invalid lab port")
    if broker_port == internal_port or (node_id == 1 and controller_port in (broker_port, internal_port)):
        fail("renderedInputs", "colliding Kafka cluster listener ports")
    alias = f"kafka-{node_id}"
    listeners = (f"SSL://0.0.0.0:{broker_port},INTERNAL://0.0.0.0:{internal_port},CONTROLLER://0.0.0.0:{controller_port}"
                 if node_id == 1 else f"SSL://0.0.0.0:{broker_port},INTERNAL://0.0.0.0:{internal_port}")
    return {
        "process.roles": "broker,controller" if node_id == 1 else "broker",
        "node.id": str(node_id),
        "controller.quorum.voters": f"1@kafka-1:{controller_port}",
        "controller.listener.names": "CONTROLLER",
        "listeners": listeners,
        "advertised.listeners": f"SSL://127.0.0.1:{broker_port},INTERNAL://{alias}:{internal_port}",
        "listener.security.protocol.map": "SSL:SSL,INTERNAL:SSL,CONTROLLER:SSL",
        "inter.broker.listener.name": "INTERNAL",
        "log.dirs": "/var/lib/kafka/data",
        "offsets.topic.replication.factor": "2",
        "transaction.state.log.replication.factor": "1",
        "transaction.state.log.min.isr": "1",
        "group.initial.rebalance.delay.ms": str(settings(config, allowed_brokers=("kafka",))["kafka"]["group.initial.rebalance.delay.ms"]),
        "auto.create.topics.enable": "false",
        "replica.lag.time.max.ms": "3000",
        "broker.heartbeat.interval.ms": "1000",
        "broker.session.timeout.ms": "3000",
        "ssl.keystore.type": "PEM",
        "ssl.keystore.key": pem("server.key"),
        "ssl.keystore.certificate.chain": pem("server.crt"),
        "ssl.truststore.type": "PEM",
        "ssl.truststore.certificates": pem("ca.crt"),
        "ssl.client.auth": "required",
        "authorizer.class.name": "org.apache.kafka.metadata.authorizer.StandardAuthorizer",
        "super.users": "User:CN=localhost;User:CN=admin",
        "allow.everyone.if.no.acl.found": "false",
        "log.retention.check.interval.ms": "1000",
    }


def properties_bytes(values):
    return ("\n".join(f"{key}={value}" for key, value in values.items()) + "\n").encode()


def sanitize_kafka_properties(data: bytes) -> bytes:
    """Redact only PEM values from the actual measured properties bytes."""
    private_fields = {b"ssl.keystore.key", b"ssl.keystore.certificate.chain", b"ssl.truststore.certificates"}
    seen, result = set(), []
    for line in data.splitlines(keepends=True):
        key, separator, value = line.partition(b"=")
        if key in private_fields:
            if key in seen or not separator:
                fail("renderedInputs", "ambiguous private Kafka property")
            seen.add(key)
            result.append(key + b"=<disposable-pem>\n")
        else:
            result.append(line)
    if seen != private_fields:
        fail("renderedInputs", "missing private Kafka property")
    return b"".join(result)


def kafka_launch(argv: list[str], row: dict, image: str) -> None:
    """Accept only the producer's supported Docker launch grammar and exact startup."""
    if argv[:2] != ["docker", "run"]:
        fail("execution", "Kafka launch is not the supported Docker run")
    options, flags, index = [], [], 2
    valued = {"--cidfile", "--name", "--label", "-p", "-v", "--tmpfs"}
    while index < len(argv) and argv[index].startswith("-"):
        name = argv[index]
        if name == "-d":
            flags.append(name); index += 1
        elif name in valued and index + 1 < len(argv):
            options.append((name, argv[index + 1])); index += 2
        else:
            fail("execution", "Kafka launch has an unsupported option or override")
    if argv[index:] != [image, "/bin/bash", "-ec", KAFKA_STARTUP] or flags != ["-d"]:
        fail("execution", "Kafka image or startup command differs from the selected producer")
    for field in ("--cidfile", "--name", "-p"):
        if sum(name == field for name, value in options) != 1:
            fail("execution", "Kafka launch has ambiguous identity or port options")
    private = row["privateRoot"]
    if ([value for name, value in options if name == "--cidfile"] != [str(Path(private) / "kafka.cid")]
            or [value for name, value in options if name == "-p"] != ["127.0.0.1::" + str(row["brokerPort"]) ]
            or [value for name, value in options if name == "-v"] != [private + ":/work:ro", private + "/kafka:/var/lib/kafka/data"]):
        fail("execution", "Kafka launch has an uncommitted or ambiguous work mount")
    for name, value in options:
        if name == "--tmpfs":
            target = value.split(":", 1)[0].rstrip("/")
            if not target or any(target == base or target.startswith(base + "/") or base.startswith(target + "/")
                                 for base in ("/work", "/var/lib/kafka/data")):
                fail("execution", "Kafka temporary mount overrides committed inputs")


def kafka_launch_v3(argv: list[str], row: dict, image: str) -> None:
    """Accept only the 2-broker KRaft Docker launch grammar on the owned disposable network."""
    if argv[:2] != ["docker", "run"]:
        fail("execution", "Kafka launch is not the supported Docker run")
    options, flags, index = [], [], 2
    valued = {"--cidfile", "--name", "--label", "--network", "--network-alias", "-p", "-v", "--tmpfs"}
    while index < len(argv) and argv[index].startswith("-"):
        name = argv[index]
        if name == "-d":
            flags.append(name); index += 1
        elif name in valued and index + 1 < len(argv):
            options.append((name, argv[index + 1])); index += 2
        else:
            fail("execution", "Kafka launch has an unsupported option or override")
    expected_startup = KAFKA_STARTUP if row["nodeId"] == 1 else KAFKA_FOLLOWER_STARTUP
    if argv[index:] != [image, "/bin/bash", "-ec", expected_startup] or flags != ["-d"]:
        fail("execution", "Kafka image or startup command differs from the selected producer")
    for field in ("--cidfile", "--name", "--network", "--network-alias", "-p"):
        if sum(name == field for name, value in options) != 1:
            fail("execution", "Kafka launch has ambiguous identity, network or port options")
    private = row["privateRoot"]
    cid_name = "kafka.cid" if row["nodeId"] == 1 else "kafka-2.cid"
    data_dir = "kafka" if row["nodeId"] == 1 else "kafka-2"
    if ([value for name, value in options if name == "--cidfile"] != [str(Path(private) / cid_name)]
            or [value for name, value in options if name == "--network"] != [row["networkName"]]
            or [value for name, value in options if name == "--network-alias"] != [row["networkAlias"]]
            or [value for name, value in options if name == "-p"] != ["127.0.0.1::" + str(row["brokerPort"])]
            or [value for name, value in options if name == "-v"] != [private + ":/work:ro", private + "/" + data_dir + ":/var/lib/kafka/data"]):
        fail("execution", "Kafka launch has an uncommitted or ambiguous network/work mount")
    for name, value in options:
        if name == "--tmpfs":
            target = value.split(":", 1)[0].rstrip("/")
            if not target or any(target == base or target.startswith(base + "/") or base.startswith(target + "/")
                                 for base in ("/work", "/var/lib/kafka/data")):
                fail("execution", "Kafka temporary mount overrides committed inputs")


def _valid_kafka_network_create(argv, net_name: str) -> bool:
    """Admit only `docker network create [--label ...] <net_name>` with no extra options."""
    if not isinstance(argv, list) or len(argv) < 4 or argv[:3] != ["docker", "network", "create"] or argv[-1] != net_name:
        return False
    index = 3
    while index < len(argv) - 1:
        argument = argv[index]
        if not isinstance(argument, str):
            return False
        if argument == "--label":
            if index + 1 >= len(argv) - 1 or not isinstance(argv[index + 1], str):
                return False
            index += 2
        elif argument.startswith("--label="):
            index += 1
        else:
            return False
    return True


def kafka_administration(argv: list, container: str | None, broker_port, internal_port=None) -> bool:
    """Match only the producer's own Kafka admin grammar, run inside the measured broker container.

    Kafka tools take their own `--config` option for topic settings such as `retention.ms`; it is not
    daprd configuration. Every other receipt, including `docker exec` into any other container or path,
    keeps the complete sidecar identification. `--app-id` and `--resources-path` still identify a
    sidecar even inside this grammar.
    """
    if not (isinstance(argv, list) and isinstance(container, str) and CONTAINER_ID.fullmatch(container) is not None and type(broker_port) is int
            and len(argv) >= 8 and argv[:3] == ["docker", "exec", container]
            and isinstance(argv[3], str) and KAFKA_TOOL.fullmatch(argv[3]) is not None):
        return False
    expected_bootstrap = [f"127.0.0.1:{broker_port}"]
    if type(internal_port) is int:
        expected_bootstrap.append(f"kafka-1:{internal_port}")
    return (argv[4] == "--bootstrap-server" and argv[5] in expected_bootstrap
            and argv[6:8] == ["--command-config", "/work/admin.properties"])


def validate_configuration_packet(directory: Path, config_path: Path | None, commands: list,
                                  executed: set[str] | bool, profile: dict) -> None:
    """Verify separate source bytes, every rendered byte and the actual execution path."""
    from dapr_broker_qualification import digest, safe_file, SHA
    from dapr_runtime_qualification import CONFIG_1192, image_reference, profile_brokers, profile_diagnostic_version
    allowed_brokers = profile_brokers(profile)
    two_broker_kafka = profile_diagnostic_version(profile) == 3
    executed_brokers = set(allowed_brokers) if executed is True else set() if executed is False else set(executed)
    if executed_brokers - set(allowed_brokers):
        fail("execution", "unexpected broker for selected profile")
    if config_path is None:
        fail("file", "independent verification requires the separate original configuration")
    retained_configuration = safe_file(directory, CONFIGURATION_PATH)
    supplied = Path(config_path)
    supplied_identity = (supplied.stat().st_dev, supplied.stat().st_ino) if supplied.is_file() else None
    packet_identities = {(path.stat().st_dev, path.stat().st_ino) for path in directory.rglob("*") if path.is_file()}
    if supplied.resolve().is_relative_to(directory.resolve()) or supplied_identity in packet_identities:
        fail("file", "independent configuration cannot be a packet file or same-file alias")
    data, config = load_configuration(supplied, profile["inputs"].get(CONFIG_1192), allowed_brokers=allowed_brokers)
    if retained_configuration.read_bytes() != data:
        fail("configuration", "retained bytes differ from the independent input")
    if json.loads(safe_file(directory, PROVENANCE_PATH).read_text()) != provenance(data, config, allowed_brokers=allowed_brokers):
        fail("provenance", "content or declared origin mismatch")
    rows = json.loads(safe_file(directory, RENDERED_PATH).read_text())
    if not isinstance(rows, list):
        fail("renderedInputs", "expected complete render inventory")
    covered, components, kafka = set(), {}, []
    for row in rows:
        index = row.get("renderReceipt")
        if type(index) is not int or not 0 <= index < len(commands):
            fail("renderedInputs", "missing render receipt")
        receipt = commands[index]
        if (receipt.get("argv") != ["CONFIGURATION", "render", row.get("kind")]
                or receipt.get("exitCode") != 0 or json.loads(receipt.get("output", "null")) != row):
            fail("renderedInputs", "render receipt mismatch")
        if row.get("kind") == "components":
            required = {"kind", "broker", "role", "mutation", "kafkaGroup", "privateRoot", "baoUrl", "resourcePath", "path", "files", "renderReceipt"}
            if set(row) != required or row["resourcePath"] in components:
                fail("renderedInputs", "invalid or duplicate component render")
            resource = Path(row["resourcePath"])
            if resource.parent != Path(row["privateRoot"]) or row["path"] != row["broker"] + "/loaded-inputs/" + resource.name:
                fail("renderedInputs", "component path substitution")
            expected = expected_components(directory / "inputs", config, row, allowed_brokers=allowed_brokers)
            if row["files"] != {name: hashlib.sha256(value).hexdigest() for name, value in expected.items()}:
                fail("renderedInputs", "requested settings or security invariants differ")
            actual = {str(path.relative_to(directory / row["path"])) for path in (directory / row["path"]).rglob("*") if path.is_file()}
            if actual != set(expected):
                fail("renderedInputs", "unlisted or missing loaded component")
            for name, value in expected.items():
                retained = row["path"] + "/" + name
                if safe_file(directory, retained).read_bytes() != value:
                    fail("renderedInputs", "effective component bytes differ")
                covered.add(retained)
            components[row["resourcePath"]] = row
        elif row.get("kind") == "kafka":
            if two_broker_kafka:
                required = {"kind", "nodeId", "networkName", "networkAlias", "path", "rawPath", "privateRoot",
                            "brokerPort", "internalPort", "controllerPort", "rawSha256", "sha256",
                            "renderReceipt", "hashReceipt", "sanitizationReceipt"}
                node_id = row.get("nodeId")
                expected_prop = "kafka.properties" if node_id == 1 else "kafka-2.properties"
                expected_alias = "kafka-1" if node_id == 1 else "kafka-2"
                if (set(row) != required or type(node_id) is not int or node_id not in (1, 2)
                        or any(existing.get("nodeId") == node_id for existing in kafka)
                        or not isinstance(row.get("networkName"), str) or not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9_.-]*", row["networkName"])
                        or row.get("networkAlias") != expected_alias
                        or not isinstance(row.get("privateRoot"), str)
                        or not isinstance(row.get("rawSha256"), str)
                        or not isinstance(row.get("sha256"), str)
                        or row.get("path") != "kafka/effective-inputs/" + expected_prop
                        or row.get("rawPath") != str(Path(row["privateRoot"]) / expected_prop)
                        or not SHA.fullmatch(row["rawSha256"])):
                    fail("renderedInputs", "invalid Kafka cluster render")
            else:
                required = {"kind", "path", "rawPath", "privateRoot", "brokerPort", "controllerPort", "rawSha256", "sha256", "renderReceipt", "hashReceipt", "sanitizationReceipt"}
                if (set(row) != required or kafka
                        or not isinstance(row.get("privateRoot"), str)
                        or not isinstance(row.get("rawSha256"), str)
                        or not isinstance(row.get("sha256"), str)
                        or row.get("path") != "kafka/effective-inputs/kafka.properties"
                        or row.get("rawPath") != str(Path(row["privateRoot"]) / "kafka.properties")
                        or not SHA.fullmatch(row["rawSha256"])):
                    fail("renderedInputs", "invalid Kafka render")
            measured = row["hashReceipt"]
            if type(measured) is not int or not 0 <= measured < index:
                fail("execution", "Kafka measured-file receipt is absent")
            measurement = commands[measured]
            if (measurement.get("argv") != ["SHA256", row["rawPath"]] or measurement.get("exitCode") != 0
                    or measurement.get("output") != row["rawSha256"]):
                fail("execution", "Kafka measured file differs from raw commitment")
            sanitized = row["sanitizationReceipt"]
            if type(sanitized) is not int or not measured < sanitized < index:
                fail("execution", "Kafka sanitization receipt is absent or reordered")
            sanitization = commands[sanitized]
            if (sanitization.get("argv") != ["SANITIZE", "kafka-properties", row["rawPath"]]
                    or sanitization.get("exitCode") != 0 or json.loads(sanitization.get("output", "null")) != {
                        "rawSha256": row["rawSha256"], "sanitizedSha256": row["sha256"]}):
                fail("execution", "Kafka sanitization is not bound to the measured raw file")
            if two_broker_kafka:
                expected = properties_bytes(kafka_cluster_settings(
                    row["nodeId"], row["brokerPort"], row["internalPort"], row["controllerPort"], config, lambda _: "<disposable-pem>"))
            else:
                expected = properties_bytes(kafka_settings(row["brokerPort"], row["controllerPort"], config, lambda _: "<disposable-pem>"))
            retained = safe_file(directory, row["path"])
            if retained.read_bytes() != expected or digest(retained) != row["sha256"]:
                fail("renderedInputs", "effective Kafka settings differ")
            covered.add(row["path"])
            kafka.append(row)
        else:
            fail("renderedInputs", "unlisted render kind")
    if two_broker_kafka and kafka:
        if (len(kafka) != 2 or {row["nodeId"] for row in kafka} != {1, 2}
                or kafka[0]["networkName"] != kafka[1]["networkName"]
                or kafka[0]["internalPort"] != kafka[1]["internalPort"]
                or kafka[0]["controllerPort"] != kafka[1]["controllerPort"]
                or kafka[0]["privateRoot"] != kafka[1]["privateRoot"]
                or kafka[0]["brokerPort"] == kafka[1]["brokerPort"]):
            fail("renderedInputs", "2-broker Kafka cluster requires distinct paired nodes 1 and 2 on one owned network")
    loaded = {str(path.relative_to(directory)) for broker in BOUNDS for folder in ("loaded-inputs", "effective-inputs")
              for path in (directory / broker / folder).rglob("*") if path.is_file()}
    if loaded != covered:
        fail("renderedInputs", "effective input inventory differs")
    launched = set()
    identities_path = directory / "execution-identities.json"
    identities = json.loads(identities_path.read_text()) if identities_path.is_file() else {}
    executable = identities.get("daprdExecutable", {})
    executable_path = executable.get("path")
    kafka_container = None
    primary_kafka = next((row for row in kafka if not two_broker_kafka or row.get("nodeId") == 1), None)
    if kafka and (directory / "kafka/image-identity.json").is_file():
        # The Kafka loop below binds this identity to the measured launch and inspection.
        kafka_identity = json.loads(safe_file(directory, "kafka/image-identity.json").read_text())
        kafka_container = kafka_identity.get("containerId") if isinstance(kafka_identity, dict) else None
    for index, receipt in enumerate(commands):
        argv = receipt["argv"]
        administration = kafka_administration(
            argv, kafka_container,
            primary_kafka["brokerPort"] if primary_kafka else None,
            primary_kafka.get("internalPort") if two_broker_kafka and primary_kafka else None,
        )
        fields = SIDECAR_FIELDS[:2] if administration else SIDECAR_FIELDS
        identified = any(argument == field or argument.startswith(field + "=") for argument in argv[1:] for field in fields)
        if not identified and (argv[0] != executable_path or argv[1:] == ["--version"]):
            continue
        fields = SIDECAR_FIELDS
        measured = executable.get("hashReceipt")
        if (argv[0] != executable_path or type(measured) is not int or not 0 <= measured < index
                or identities.get("preflightPassed") is not True):
            fail("execution", "sidecar executable lacks the measured Dapr preflight binding")
        measurement = commands[measured]
        expected_binary = profile["runtime"]["binarySha256"]
        if (measurement.get("argv") != ["SHA256", executable_path] or measurement.get("exitCode") != 0
                or measurement.get("output") != expected_binary or identities.get("daprdSha256") != expected_binary):
            fail("execution", "sidecar executable differs from the measured Dapr binary")
        if (any(argument.startswith(field + "=") for argument in argv for field in fields)
                or any(argv.count(field) != 1 for field in fields)):
            fail("execution", "ambiguous or incomplete sidecar configuration")
        try:
            resource = argv[argv.index("--resources-path") + 1]
            row = components[resource]
            if (argv[argv.index("--app-id") + 1] != row["role"] or index <= row["renderReceipt"]
                    or argv[argv.index("--config") + 1] != str(Path(resource) / "config.yaml")):
                fail("execution", "sidecar differs from committed configuration")
        except (KeyError, IndexError):
            fail("execution", "sidecar uses an uncommitted resource path")
        launched.add((row["broker"], row["role"]))
    net_creates = []
    if two_broker_kafka and kafka:
        net_name = kafka[0]["networkName"]
        net_creates = [
            (idx, receipt["output"].strip()) for idx, receipt in enumerate(commands)
            if _valid_kafka_network_create(receipt.get("argv"), net_name)
            and receipt.get("exitCode") == 0
            and isinstance(receipt.get("output"), str)
            and SHA.fullmatch(receipt["output"].strip())
        ]
        if not net_creates and "kafka" in executed_brokers:
            fail("execution", "2-broker Kafka cluster lacks owned Docker network creation receipt")
    created_network_ids = {net_id for _, net_id in net_creates}
    image = image_reference(profile, "kafka")
    matched_kafka_launches = set()
    for row in kafka:
        launches = []
        expected_suffix = "-kafka" if (not two_broker_kafka or row["nodeId"] == 1) else "-kafka-2"
        expected_prop = "kafka.properties" if (not two_broker_kafka or row["nodeId"] == 1) else "kafka-2.properties"
        for index, receipt in enumerate(commands):
            argv = receipt.get("argv")
            if not isinstance(argv, list) or argv[:2] not in (["docker", "run"], ["docker", "create"]):
                continue
            # Other brokers share the same work mount. Identify each Kafka node from its
            # image, properties use or exact producer container-name suffix.
            named_node = any(argument == "--name" and position + 1 < len(argv) and isinstance(argv[position + 1], str) and argv[position + 1].endswith(expected_suffix)
                             for position, argument in enumerate(argv))
            prop_match = any(isinstance(part, str) and expected_prop in part for part in argv[2:])
            if two_broker_kafka:
                if not named_node and not prop_match:
                    continue
            else:
                if not named_node and not any((isinstance(part, str) and "kafka.properties" in part) or part == image for part in argv[2:]):
                    continue
            if two_broker_kafka:
                kafka_launch_v3(argv, row, image)
            else:
                kafka_launch(argv, row, image)
            matched_kafka_launches.add(index)
            if receipt.get("exitCode") != 0:
                if "kafka" in executed_brokers:
                    fail("execution", "Kafka creation failed beside an observed vector")
                continue
            output_text = receipt.get("output")
            container_id = output_text.strip() if isinstance(output_text, str) else ""
            if not SHA.fullmatch(container_id):
                fail("execution", "Kafka creation lacks its resulting container identity")
            identity = json.loads(safe_file(directory, "kafka/image-identity.json").read_text())
            if not isinstance(identity, dict):
                fail("execution", "Kafka image-identity must be a JSON object")
            if two_broker_kafka and row["nodeId"] == 2:
                node_identity = identity.get("follower")
                if (not isinstance(node_identity, dict)
                        or node_identity.get("containerId") != container_id
                        or node_identity.get("requestedImage") != image
                        or node_identity.get("containerId") == identity.get("containerId")):
                    fail("execution", "Kafka follower container differs from its selected creation")
                net_info = identity.get("network")
                net_id = net_info.get("id") if isinstance(net_info, dict) else None
                if (not isinstance(net_info, dict) or net_info.get("name") != row["networkName"]
                        or not isinstance(net_id, str) or not SHA.fullmatch(net_id)
                        or net_id not in created_network_ids):
                    fail("execution", "Kafka cluster image-identity lacks owned network binding")
            else:
                node_identity = identity
                if identity.get("containerId") != container_id or identity.get("requestedImage") != image:
                    fail("execution", "Kafka resulting container differs from its selected creation")
            inspections = []
            for observed_index, observed in enumerate(commands):
                if observed.get("argv") != ["docker", "inspect", container_id] or observed.get("exitCode") != 0:
                    continue
                try:
                    values = json.loads(observed.get("output", "null"))
                except (TypeError, ValueError):
                    continue
                if (isinstance(values, list) and len(values) == 1 and isinstance(values[0], dict) and values[0].get("Id") == container_id
                        and isinstance(values[0].get("Config"), dict) and values[0]["Config"].get("Image") == image
                        and values[0].get("Image") == node_identity.get("imageId") and observed_index > index):
                    inspections.append(observed_index)
            if not inspections:
                fail("execution", "Kafka resulting container lacks its native identity observation")
            launches.append(index)
        if not launches and "kafka" in executed_brokers:
            fail("execution", "Kafka configuration lacks a broker execution receipt")
        if any(index <= row["renderReceipt"] for index in launches):
            fail("execution", "Kafka launch precedes configuration commitment")
        if two_broker_kafka and launches:
            if not net_creates:
                fail("execution", "2-broker Kafka cluster lacks owned Docker network creation receipt")
            if any(index <= net_creates[0][0] for index in launches):
                fail("execution", "Kafka launch precedes owned Docker network creation")
    if two_broker_kafka:
        for index, receipt in enumerate(commands):
            if index in matched_kafka_launches:
                continue
            argv = receipt.get("argv")
            if not isinstance(argv, list) or argv[:2] not in (["docker", "run"], ["docker", "create"]):
                continue
            if any(part == image or (isinstance(part, str) and ("kafka.properties" in part or "kafka-2.properties" in part)) for part in argv[2:]):
                fail("execution", "uncommitted or rogue Kafka container launch detected")
    if (("kafka" in executed_brokers and (len(kafka) != 2 if two_broker_kafka else not kafka))
            or not {(broker, role) for broker in executed_brokers for role in ROLES[:2]}.issubset(launched)):
        fail("execution", "observed vectors lack their broker's configured publishers and consumers")
