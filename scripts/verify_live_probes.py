"""Verify a running Development AppHost without printing credentials or response bodies."""

import argparse
import http.client
import json
import ssl
import subprocess
import sys
from urllib.parse import urlsplit


# Representative classified operations, with no user credentials or application payloads.
OPERATIONS = {
    "eventstore": ("POST", "/api/v1/commands"),
    "eventstore-admin": ("GET", "/api/v1/admin/streams/commands"),
    "eventstore-admin-ui": ("GET", "/recovery"),
    "sample": ("POST", "/process"),
    "sample-api": ("GET", "/api/tenant-a/counter/example"),
    "sample-blazor-ui": ("GET", "/"),
    "tenants": ("POST", "/process"),
    "tenants-api": ("GET", "/api/tenants/security-test"),
    "eventstore-test-subscriber": ("GET", "/events"),
}
RECEIVERS = {"eventstore": 21001, "eventstore-admin": 21002, "sample": 21003,
             "tenants": 21004, "eventstore-test-subscriber": 21005}
# The unactivated Development graph intentionally has no committed routing catalog.
# The separate private fixture exercises the activated receivers.
READINESS = {
    "eventstore": {"dapr-actor-store", "dapr-sidecar", "dapr-actor-placement", "dapr-statestore",
                   "dapr-secretstore", "dapr-app-channel-token", "jwt-contract", "route-catalog",
                   "projection-delivery-writer-protocol", "projection-delivery-unresolved-conflict"},
    "eventstore-admin": {"dapr-statestore", "jwt-contract"},
    "eventstore-admin-ui": {"dapr-downstream", "jwt-contract", "dapr-secretstore"},
    "sample": {"dapr-sidecar", "route-catalog", "jwt-contract", "dapr-secretstore"},
    "sample-api": {"dapr-downstream", "route-catalog", "jwt-contract"},
    "sample-blazor-ui": {"dapr-downstream", "jwt-contract"},
    "tenants": {"dapr-sidecar", "route-catalog", "jwt-contract", "dapr-secretstore", "dependency-1"},
    "tenants-api": {"jwt-contract", "dependency-1"},
    "eventstore-test-subscriber": {"dapr-sidecar", "route-catalog", "jwt-contract", "dapr-secretstore", "dependency-1"},
}
# The compatibility writer numbers every check. SDK 8.1.0 adds JWT on both hosts.
TENANTS_PACKAGE_READINESS = {
    "7.6.0": {"tenants": 3, "tenants-api": 1},
    "8.1.0": {"tenants": 4, "tenants-api": 2},
}
HEALTH = {
    "healthCheckPath": "/alive", "healthProbeInterval": "5s",
    "healthProbeTimeout": "500ms", "healthThreshold": 3,
}


def require(condition, field):
    if not condition:
        raise ValueError(field)


def endpoint(resource, scheme):
    url, = [urlsplit(entry["url"]) for entry in resource["urls"] if entry["name"] == scheme]
    require(url.scheme == scheme and url.hostname in ("localhost", "127.0.0.1") and url.port, "listener")
    return url


def request(url, path, context, method="GET"):
    connection = (http.client.HTTPSConnection(url.hostname, url.port, context=context, timeout=10)
                  if url.scheme == "https" else http.client.HTTPConnection(url.hostname, url.port, timeout=10))
    try:
        connection.request(method, path)
        response = connection.getresponse()
        return response.status, response.read(65537)
    finally:
        connection.close()


def verify_sidecar(name, resources, address, context):
    sidecar = resources[name + "-dapr-cli"]
    args = sidecar["properties"]["resource.appArgs"]
    expected = {"--app-id": name, "--app-port": str(address.port), "--app-protocol": "http"}
    if name in RECEIVERS:
        expected.update({"--dapr-internal-grpc-port": str(RECEIVERS[name]),
                         "--app-health-check-path": "/alive", "--app-health-probe-interval": "5",
                         "--app-health-probe-timeout": "500", "--app-health-threshold": "3"})
        require(args.count("--enable-app-health-check") == 1, "app health disabled")
    else:
        require(not any("app-health" in arg for arg in args), "outbound sidecar polling")
    for key, value in expected.items():
        require(args.count(key) == 1 and args[args.index(key) + 1] == value, key)
    status, data = request(endpoint(sidecar, "http"), "/v1.0/metadata", context)
    require(status == 200, "metadata")
    metadata = json.loads(data)
    channel = metadata["appConnectionProperties"]
    require(metadata["id"] == name and channel["port"] == address.port and channel["protocol"] == "http", "channel")
    require(channel.get("health") == (HEALTH if name in RECEIVERS else None), "app health metadata")


def verify(name, resources, context, outage, tenants_sdk):
    app = resources[name]
    address = endpoint(app, "http")
    if not outage or name != "eventstore-admin":
        verify_sidecar(name, resources, address, context)
    else:
        require(resources[name + "-dapr-cli"]["state"] != "Running", "Admin sidecar still running")
    listener = address
    require(set(app["healthReports"]) == {f"{name}_{listener.scheme}_/ready_200_check"}, "Aspire probe")
    statuses = []
    for path in ("/alive", "/ready", "/health"):
        code, body = request(listener, path, context)
        statuses.append(code)
        if path == "/alive":
            require((code, body) == (200, b"Healthy"), path)
            continue
        require(len(body) <= 16384, "response bound")
        report = json.loads(body)
        require(set(report) == {"status", "results"} and report["results"], "report")
        require(report["status"] in ("Healthy", "Degraded", "Unhealthy"), "status")
        require(code == (503 if report["status"] == "Unhealthy" else 200), path)
        checks = READINESS[name].copy()
        if path == "/health":
            checks.add("self")
            if name == "eventstore":
                checks.update({"dapr-pubsub", "dapr-configstore"})
        if tenants_sdk and name in ("tenants", "tenants-api"):
            count = TENANTS_PACKAGE_READINESS[tenants_sdk][name] + int(path == "/health")
            checks = {f"dependency-{index}" for index in range(1, count + 1)}
        require(set(report["results"]) == checks, "dependency inventory")
        for check in report["results"].values():
            require(set(check) == {"status", "reason", "duration"}, "unsafe check fields")
            require(check["reason"] == {"Healthy": "ok", "Degraded": "degraded",
                                        "Unhealthy": "unavailable"}[check["status"]], "reason")
    expected_code = 200 if not outage and name in {"eventstore-admin", "eventstore-admin-ui"} else 503
    require(statuses == [200, expected_code, expected_code], f"expected {expected_code} on readiness and health, observed {statuses[1:]}")
    require(app["healthStatus"] == ("Healthy" if statuses[1] == 200 else "Unhealthy"), "Aspire readiness")
    method, path = OPERATIONS[name]
    url = endpoint(app, "https") if name.endswith("-api") else address
    denial, body = request(url, path, context, method)
    require(denial == 401, "anonymous access")
    if body:
        problem = json.loads(body)
        require(problem.get("status") == 401 and set(problem) <= {
            "type", "title", "status", "detail", "instance", "reasonCode", "correlationId", "traceId"
        }, "denial payload")
    print(name, "alive/ready/health", *statuses, "protected", denial, "Aspire", app["healthStatus"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ca", help="Public PEM for the local ASP.NET Core development certificate")
    profiles = parser.add_mutually_exclusive_group()
    profiles.add_argument("--tenants-81", dest="tenants_sdk", action="store_const", const="8.1.0",
                          help="Check Tenants built with EventStore SDK packages 8.1.0")
    profiles.add_argument("--tenants-76", dest="tenants_sdk", action="store_const", const="7.6.0",
                          help="Check Tenants built with EventStore SDK packages 7.6.0")
    parser.add_argument("--admin-outage", action="store_true",
                        help="Expect the Admin sidecar stopped and both Admin hosts unready")
    options = parser.parse_args()
    context = ssl.create_default_context(cafile=options.ca)
    snapshot = subprocess.check_output(["aspire", "describe", "--non-interactive", "--format", "Json"])
    rows = json.loads(snapshot)["resources"]
    resources = {row["displayName"]: row for row in rows}
    require(len(rows) == len(resources), "duplicate resource")
    require({key.removesuffix("-dapr-cli") for key in resources if key.endswith("-dapr-cli")} == set(OPERATIONS),
            "sidecar inventory (enable the test subscriber)")
    failures = 0
    for name in OPERATIONS:
        try:
            verify(name, resources, context, options.admin_outage, options.tenants_sdk)
        except (ValueError, KeyError, TypeError, IndexError, OSError, http.client.HTTPException) as error:
            failures += 1
            print(name, "failed", str(error) if type(error) is ValueError else type(error).__name__, file=sys.stderr)
    return int(failures != 0)


if __name__ == "__main__":
    sys.exit(main())
