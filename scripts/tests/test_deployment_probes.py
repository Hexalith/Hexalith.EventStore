"""Deployment health overlays must round-trip and fail on drift before promotion."""

import json
from pathlib import Path
import unittest

import yaml

from deploy.probes import UniqueLoader, compose, kubernetes


ROOT = Path(__file__).resolve().parents[2]
INBOUND = ("eventstore", "eventstore-admin", "sample")
OUTBOUND = ("eventstore-admin-ui", "sample-api", "sample-blazor-ui")
APPS = INBOUND + OUTBOUND


def workloads():
    return [{"kind": "Deployment", "metadata": {"name": name}, "spec": {"template": {
        "spec": {"containers": [{"name": name, "ports": [{"containerPort": 8080}]}]},
    }}} for name in APPS]


def services():
    result = {name: {"environment": {"ASPNETCORE_HTTP_PORTS": "8080"}} for name in APPS}
    result["eventstore-admin-ui"]["depends_on"] = ["eventstore-admin"]
    for name in ("sample", "sample-api", "sample-blazor-ui"):
        result[name]["depends_on"] = ["eventstore"]
    for name in APPS:
        result[name + "-dapr"] = {
            "network_mode": "service:" + name, "depends_on": [name],
            "command": ["./daprd", "--app-id", name, "--config", "/config/acl.yaml"],
        }
    return result


class DeploymentProbes(unittest.TestCase):
    def test_rendered_helm_and_compose_match_manifest_and_samples(self):
        apps = workloads()
        docker = [{"services": services()}]
        kubernetes(apps, False)
        compose(docker, False)
        apps = list(yaml.load_all(yaml.safe_dump_all(apps), Loader=UniqueLoader))
        docker = list(yaml.load_all(yaml.safe_dump_all(docker), Loader=UniqueLoader))
        kubernetes(apps, True)
        compose(docker, True)
        sample = yaml.load((ROOT / "samples/deploy/kubernetes/dapr-annotations-example.yaml").read_text(),
                           Loader=UniqueLoader)
        manifest = json.loads((ROOT / "module/hexalith.module-manifest.v2.json").read_text())
        self.assertIn({"server": "gateway", "kind": "http", "endpoint": "/ready"},
                      manifest["modules"][0]["lifecycle"]["readiness"])
        for deployment in apps:
            name = deployment["metadata"]["name"]
            pod = deployment["spec"]["template"]
            annotations = pod["metadata"]["annotations"]
            container = pod["spec"]["containers"][0]
            args = docker[0]["services"][name + "-dapr"]["command"]
            self.assertEqual(args[args.index("--app-port") + 1], "8080")
            self.assertEqual(args[args.index("--config") + 1], "/config/acl.yaml")
            self.assertEqual(annotations["dapr.io/app-id"], name)
            self.assertEqual(container["readinessProbe"]["httpGet"]["path"], "/ready")
            for key in ("startupProbe", "livenessProbe"):
                self.assertEqual(container[key]["httpGet"], {"path": "/alive", "port": 8080})
            self.assertEqual("--enable-app-health-check" in args, name in INBOUND)
            if name in INBOUND:
                for flag, value in (("app-health-check-path", "/alive"), ("app-health-probe-interval", "5"),
                                    ("app-health-probe-timeout", "500"), ("app-health-threshold", "3")):
                    self.assertEqual(annotations["dapr.io/" + flag], value)
                    self.assertEqual(args[args.index("--" + flag) + 1], value)
            else:
                self.assertFalse(any("app-health" in key for key in annotations))
            if name in ("eventstore", "sample"):
                for key, value in annotations.items():
                    self.assertEqual(sample[name + "_annotations"][key], value)
                for key, value in sample[name + "_probes"].items():
                    self.assertEqual(container[key], value)

    def test_only_dapr_owns_its_app_health_annotations(self):
        apps = workloads()
        annotations = {"monitoring.dapr.io/app-health-label": "custom", "dapr.io/config": "acl"}
        apps[0]["spec"]["template"]["metadata"] = {"annotations": annotations}
        kubernetes(apps, False)
        kubernetes(apps, True)
        self.assertEqual(annotations["monitoring.dapr.io/app-health-label"], "custom")
        self.assertEqual(annotations["dapr.io/config"], "acl")
        annotations["dapr.io/app-health-label"] = "custom"
        for check in (False, True):
            with self.subTest(check=check), self.assertRaises(ValueError):
                kubernetes(apps, check)

    def test_only_dapr_app_health_annotations_are_checked_against_the_workload(self):
        apps = workloads()
        unrelated = {"monitoring.dapr.io/app-health-threshold": "10", "dapr.io/config": "accesscontrol"}
        apps[0]["spec"]["template"]["metadata"] = {"annotations": unrelated.copy()}
        kubernetes(apps, False)
        kubernetes(apps, True)
        annotations = apps[0]["spec"]["template"]["metadata"]["annotations"]
        for key, value in unrelated.items():
            self.assertEqual(annotations[key], value)

        annotations["dapr.io/app-health-unknown"] = "true"
        for check in (False, True):
            with self.subTest(check=check), self.assertRaises(ValueError):
                kubernetes(apps, check)

    def test_rejects_stale_incomplete_and_duplicate_workloads(self):
        for mutation in (
            lambda docs: docs.pop(),
            lambda docs: docs.append({"kind": "Pod", **docs[0]["spec"]["template"]}),
            lambda docs: docs.append({"kind": "CronJob", "metadata": {"name": "stale"},
                                      "spec": {"jobTemplate": {"spec": docs[0]["spec"]}}}),
            lambda docs: docs.append(docs[0]),
            lambda docs: docs[0]["metadata"].update(name="eventstore-test-subscriber"),
            lambda docs: docs[0]["spec"]["template"]["metadata"]["annotations"].pop("dapr.io/app-health-threshold"),
            lambda docs: docs[-1]["spec"]["template"]["metadata"]["annotations"].update({"dapr.io/app-health-check-path": "/ready"}),
            lambda docs: docs[0]["spec"]["template"]["spec"]["containers"][0]["livenessProbe"]["httpGet"].update(port=8090),
            lambda docs: docs[0]["spec"]["template"]["spec"]["containers"][0]["startupProbe"]["httpGet"].update(path="/ready"),
        ):
            docs = workloads()
            kubernetes(docs, False)
            mutation(docs)
            with self.assertRaises((ValueError, KeyError)):
                kubernetes(docs, True)

    def test_aspire_deployment_names_and_listener_bindings(self):
        apps = workloads()
        for app in apps:
            app["metadata"]["name"] += "-deployment"
        container = apps[0]["spec"]["template"]["spec"]["containers"][0]
        container["envFrom"] = [{"configMapRef": {"name": "eventstore-config"}}]
        config = {"kind": "ConfigMap", "metadata": {"name": "eventstore-config"}, "data": {"HTTP_PORTS": "8080"}}
        kubernetes([*apps, config], False)
        kubernetes([*apps, config], True)
        config["data"]["HTTP_PORTS"] = "8090"
        with self.assertRaises(ValueError):
            kubernetes([*apps, config], True)
        config["data"]["HTTP_PORTS"] = "8080"
        container["env"] = [{"name": "ASPNETCORE_URLS", "value": "https://+:8080"}]
        with self.assertRaises(ValueError):
            kubernetes([*apps, config], True)

    def test_rejects_unannotated_hosts_outside_publish_graph(self):
        for name in ("tenants", "tenants-api", "eventstore-test-subscriber", "eventstore-operations"):
            with self.subTest(name=name):
                apps = workloads()
                apps.append({"kind": "Deployment", "metadata": {"name": name + "-deployment"},
                             "spec": {"template": {"spec": {"containers": [{"name": name}]}}}})
                with self.assertRaises(ValueError):
                    kubernetes(apps, False)
                with self.assertRaises(ValueError):
                    compose([{"services": {**services(), name: {}}}], False)

    def test_sidecar_can_start_while_app_is_unready(self):
        doc = {"services": services()}
        doc["services"]["sample-dapr"]["depends_on"] = {"sample": {"condition": "service_started"}}
        compose([doc], False)
        compose([doc], True)

    def test_rejects_stale_flags_or_docker_ordering(self):
        for mutate in (
            lambda svc: svc["sample-dapr"]["command"].remove("--enable-app-health-check"),
            lambda svc: svc["sample-dapr"]["command"].extend(["--app-id", "stale"]),
            lambda svc: svc["sample-dapr"]["depends_on"].clear(),
            lambda svc: svc["sample"]["depends_on"].clear(),
            lambda svc: svc["sample-api"].update(depends_on={"eventstore": {"condition": "service_healthy"}}),
            lambda svc: svc["eventstore-admin-ui"].update(depends_on=["eventstore"]),
            lambda svc: svc["eventstore"].update(depends_on=["sample"]),
            lambda svc: svc["sample-dapr"]["depends_on"].append("eventstore-dapr"),
            lambda svc: svc["sample-dapr"].update(depends_on="sample"),
            lambda svc: svc["sample-dapr"].update(depends_on={"sample": {"condition": "service_healthy"}}),
            lambda svc: svc["sample-dapr"].update(depends_on={"sample": {"condition": "service_started", "required": False}}),
            lambda svc: svc["sample-dapr"].update(command=[arg.lstrip("-") if arg == "--enable-app-health-check" else arg
                                                          for arg in svc["sample-dapr"]["command"]]),
            lambda svc: svc["sample-dapr"]["command"].insert(1, "invalid"),
            lambda svc: svc["sample-dapr"]["command"].append("false"),
            lambda svc: svc["sample"]["environment"].update(HTTP_PORTS="8090"),
            lambda svc: svc["sample"]["environment"].update(ASPNETCORE_HTTP_PORTS="8090"),
            lambda svc: svc["sample-api-dapr"]["command"].append("--enable-app-health-check"),
            lambda svc: svc["sample-api-dapr"]["command"].extend(["--enable-mtls", "-enable-app-health-check"]),
            lambda svc: svc["eventstore-dapr"]["command"].extend(["--enable-mtls", "-app-health-check-path=/ready"]),
            lambda svc: svc["sample"]["healthcheck"].update(test=["NONE"]),
            lambda svc: svc.update({"extra-dapr": {}}),
        ):
            doc = {"services": services()}
            compose([doc], False)
            mutate(doc["services"])
            with self.assertRaises((ValueError, KeyError)):
                compose([doc], True)
