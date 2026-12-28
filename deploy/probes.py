"""Render or verify the health portion of the EventStore AppHost deployment overlays."""

import argparse
from copy import deepcopy
import sys

import yaml


# Only the six AppHost publish projects belong here. Local proof and Tenants hosts
# have separate deployment owners. Keep caller-only sidecars out of inbound gating.
RECEIVERS = {"eventstore", "eventstore-admin", "sample"}
CALLERS = {"eventstore-admin-ui", "sample-api", "sample-blazor-ui"}
PROJECTS = RECEIVERS | CALLERS
EXTERNAL = {"tenants", "tenants-api", "eventstore-test-subscriber", "eventstore-operations"}
HEALTH = {
    "enable-app-health-check": "true",
    "app-health-check-path": "/alive",
    "app-health-probe-interval": "5",
    "app-health-probe-timeout": "500",
    "app-health-threshold": "3",
}
PROBES = {
    "startupProbe": {"httpGet": {"path": "/alive", "port": 8080}, "failureThreshold": 30, "periodSeconds": 2},
    "livenessProbe": {"httpGet": {"path": "/alive", "port": 8080}},
    "readinessProbe": {"httpGet": {"path": "/ready", "port": 8080}, "timeoutSeconds": 5},
}


class UniqueLoader(yaml.SafeLoader):
    def construct_mapping(self, node, deep=False):
        result = super().construct_mapping(node, deep)
        if len(result) != len(node.value):
            raise ValueError("duplicate key")
        return result


def require(condition):
    if not condition:
        raise ValueError("probe topology mismatch")


def assign(mapping, expected, check):
    for key, value in expected.items():
        if check or key in mapping:
            require(mapping[key] == value)
        else:
            mapping[key] = deepcopy(value)


def validate_listener(environment):
    for key, value in environment.items():
        key = key.upper()
        if key in ("HTTP_PORTS", "ASPNETCORE_HTTP_PORTS", "DOTNET_HTTP_PORTS"):
            require(str(value) == "8080")
        if key in ("URLS", "ASPNETCORE_URLS", "DOTNET_URLS"):
            require(value in ("http://+:8080", "http://*:8080", "http://0.0.0.0:8080"))


def kubernetes(documents, check):
    configs = {doc["metadata"]["name"]: doc.get("data", {}) for doc in documents
               if doc and doc.get("kind") == "ConfigMap"}
    seen = set()
    for doc in documents:
        if not doc:
            continue
        kind = doc["kind"]
        if kind == "Pod":
            pod = doc
        elif kind == "CronJob":
            pod = doc["spec"]["jobTemplate"]["spec"]["template"]
        elif kind in ("Deployment", "StatefulSet", "DaemonSet", "Job", "ReplicaSet"):
            pod = doc["spec"]["template"]
        else:
            require(kind != "List")
            continue
        annotations = pod.setdefault("metadata", {}).setdefault("annotations", {})
        name = doc["metadata"]["name"].removesuffix("-deployment")
        require(name not in EXTERNAL)
        if name not in PROJECTS:
            require("dapr.io/app-id" not in annotations and annotations.get("dapr.io/enabled") != "true")
            continue
        require(doc["kind"] == "Deployment" and name not in seen)
        seen.add(name)
        container, = [item for item in pod["spec"]["containers"] if item["name"] == name]
        require(any(port["containerPort"] == 8080 and port.get("protocol", "TCP") == "TCP"
                    for port in container["ports"]))
        validate_listener({item["name"]: item.get("value") for item in container.get("env", [])})
        for source in container.get("envFrom", []):
            if "configMapRef" in source:
                validate_listener(configs[source["configMapRef"]["name"]])
        settings = {"enabled": "true", "app-id": name, "app-port": "8080", "app-protocol": "http"}
        if name in RECEIVERS:
            settings.update(HEALTH)
        expected = {"dapr.io/" + key: value for key, value in settings.items()}
        for key in annotations:
            namespace, _, annotation = key.partition("/")
            if namespace == "dapr.io" and "app-health" in annotation:
                require(key in expected)
        assign(annotations, expected, check)
        assign(container, PROBES, check)
    require(seen == PROJECTS)


def validate_start_order(service, peer=None):
    dependencies = service.get("depends_on", [])
    require(isinstance(dependencies, (dict, list)))
    peers = [key for key in dependencies if key in PROJECTS or key.endswith("-dapr")]
    require(peers == ([peer] if peer else []))
    if peer and isinstance(dependencies, dict):
        wait = dependencies[peer]
        require(wait["condition"] == "service_started" and wait.get("required", True) is True)


def compose(documents, check):
    doc, = documents
    services = doc["services"]
    require(EXTERNAL.isdisjoint(services))
    require({key for key in services if key.endswith("-dapr")} == {name + "-dapr" for name in PROJECTS})
    for key, service in services.items():
        if not key.endswith("-dapr"):
            require("app-id" not in str(service.get("command", "")))
    for name in PROJECTS:
        app = services[name]
        sidecar = services[name + "-dapr"]
        require(sidecar["network_mode"] == "service:" + name)
        validate_start_order(sidecar, name)
        peer = "eventstore-admin" if name == "eventstore-admin-ui" else "eventstore" if name.startswith("sample") else None
        validate_start_order(app, peer)
        environment = app.get("environment", {})
        if isinstance(environment, list):
            environment = dict(item.split("=", 1) for item in environment)
        validate_listener(environment)
        args = sidecar["command"]
        require(isinstance(args, list) and "--" not in args)
        flags = {"app-id": name, "app-port": "8080", "app-protocol": "http"}
        if name in RECEIVERS:
            flags.update(HEALTH)
        seen = set()
        index = 1 if args and args[0].split("/")[-1] == "daprd" else 0
        while index < len(args):
            arg = args[index]
            require(arg.startswith("--") and not arg.startswith("---"))
            key = arg[2:].split("=")[0]
            index += 1
            if key not in flags and "app-health" not in key:
                if "=" not in arg and index < len(args) and not args[index].startswith("-"):
                    index += 1
                continue
            require(key in flags and key not in seen and "=" not in arg)
            seen.add(key)
            if key != "enable-app-health-check":
                require(args[index] == flags[key])
                index += 1
        require("app-id" in seen)
        for key in (key for key in flags if key not in seen):
            require(not check)
            args.append("--" + key)
            if key != "enable-app-health-check":
                args.append(flags[key])
        assign(app, {"healthcheck": {
            "test": ["CMD", "wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/ready"],
            "interval": "10s", "timeout": "5s", "retries": 3, "start_period": "60s",
        }}, check)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("target", choices=["k8s", "docker"])
    parser.add_argument("--check", action="store_true", help="Reject absent or stale probe configuration")
    options = parser.parse_args()
    try:
        docs = list(yaml.load_all(sys.stdin, Loader=UniqueLoader))
        (kubernetes if options.target == "k8s" else compose)(docs, options.check)
    except (ValueError, KeyError, TypeError, IndexError, AttributeError, yaml.YAMLError):
        sys.exit("Invalid or incomplete EventStore probe topology")
    if not options.check:
        yaml.safe_dump_all(docs, sys.stdout, sort_keys=False)


if __name__ == "__main__":
    main()
