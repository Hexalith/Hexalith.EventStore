#!/usr/bin/env python3
"""Run Story 3.21 only on owned local resources; never connects to Kubernetes.

Docker is stage one of the retained rollout plan, not target-path proof. The
complete matrix always emits PASS or explicit FAIL; missing execution is FAIL.
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import signal
import socket
import ssl
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
from datetime import datetime, timezone

from dapr_broker_qualification import (AUTHORIZER_LOG_FILE_CAPTURE_ARGV, BROKERS, SCENARIOS, PRESSURE_POLICY,
    PRESSURE_PATTERN, PRESSURE_DEFINITION, attributable_denial, pressure_rejection,
    kafka_b1_deny_audit_pattern, kafka_group_available, kafka_isr_degraded, kafka_isr_recovered, digest, evaluate,
    missing_binding_absent, rabbitmq_pressure_effective, reconcile_publications, validate_profile, write_json)

from dapr_platform_broker_configuration import (CONFIGURATION_PATH, KAFKA_FOLLOWER_STARTUP, KAFKA_STARTUP,
    PROVENANCE_PATH, RENDERED_PATH, load_configuration, provenance, component_source, apply_resiliency,
    kafka_cluster_settings, kafka_settings, properties_bytes, sanitize_kafka_properties)

from dapr_runtime_qualification import (CAPTURE_BLOCKED, CONFIG_1192, PLATFORM_PROFILES, CustodyError,
    ExclusiveDocker, candidate_evidence, capture_tools, control_binary_sha, image_reference, load_profile,
    profile_brokers, profile_diagnostic_version, profile_path, source_input, child_docker, cleanup_child_resources,
    resource_journal, register_private_custody)

ROOT = Path(__file__).resolve().parents[1]


def utc():
    return datetime.now(timezone.utc).isoformat()


def port():
    with socket.socket() as channel:
        channel.bind(("127.0.0.1", 0))
        return channel.getsockname()[1]


class Run:
    @staticmethod
    def input_selection(args):
        profile_bytes, profile = load_profile(args.profile, ROOT)
        allowed = profile_brokers(profile)
        brokers_arg = getattr(args, "brokers", None)
        if brokers_arg is not None and brokers_arg.split(",") != list(allowed):
            raise ValueError("brokers: selected profile requires exact --brokers " + ",".join(allowed))
        config_path = getattr(args, "platform_config", None)
        if (profile_path(profile) in PLATFORM_PROFILES) != (config_path is not None):
            raise ValueError("platformConfig: configuration and explicit platform profile are required together")
        configuration_bytes, configuration = None, None
        if config_path is not None:
            configuration_bytes, configuration = load_configuration(
                config_path, profile["inputs"].get(CONFIG_1192), allowed_brokers=allowed)
        return profile_bytes, profile, configuration_bytes, configuration

    def __init__(self, args):
        selection = self.input_selection(args)
        if selection[1].get("captureAdmission") == "blocked":
            raise ValueError(CAPTURE_BLOCKED)
        self._initialize_packet(args, selection)

    def _initialize_packet(self, args, selection):
        self.args = args
        self.output = args.output.resolve()
        self.profile_bytes, self.profile, configuration_bytes, self.platform_configuration = selection
        # Validate capture code before creating any directories.
        tools = capture_tools(ROOT) if candidate_evidence(self.profile) else (
            "qualify-dapr-brokers.py", "dapr_broker_qualification.py", "dapr_runtime_qualification.py")
        self.output.mkdir(parents=True, exist_ok=False)
        self.receipts = []
        self.containers = []
        self.networks = []
        self.processes = []
        self.kafka_network = None
        self.kafka_network_id = None
        self.kafka_follower_container = None
        self.broker2_port = None
        self.kafka_internal_port = None
        self.run_id = "story-3-21-" + secrets.token_hex(8)
        self.private_parent = Path(tempfile.mkdtemp(prefix="story-3-21-private-"))
        self.private_parent.chmod(0o700)
        register_private_custody(self)
        # Container service users need traversal of the mount root. The host
        # parent remains 0700 and is never mounted or retained.
        self.private = self.private_parent / "work"
        self.private.mkdir(mode=0o755)
        self.redactions = []
        self.packet = {"schemaVersion": 3 if self.platform_configuration is not None else 2, "profile": profile_path(self.profile), "productionEligible": False, "selectedBroker": None, "brokers": {}}
        self.rendered_inputs = []
        if self.platform_configuration is not None:
            config_destination = self.output / CONFIGURATION_PATH
            config_destination.parent.mkdir(parents=True)
            config_destination.write_bytes(configuration_bytes)
            write_json(self.output / PROVENANCE_PATH, provenance(
                configuration_bytes, self.platform_configuration, allowed_brokers=profile_brokers(self.profile)))
        self.identities = {"stage": "local-docker-first-stage", "targetProof": False, "preflightPassed": False}
        self.before = {}
        self.context = None
        self.docker_owner = None
        self.cleanup_complete = True
        self.cleanup_errors = []
        self.retained_inputs = self.output / "inputs"
        all_inputs = set(self.profile["inputs"]) | {profile_path(self.profile)}
        all_inputs.update(x["manifest"]["path"] for x in self.profile["images"].values())
        if candidate_evidence(self.profile):
            all_inputs.add(self.profile["chart"]["path"])
            for image in self.profile["images"].values():
                all_inputs.update(child["path"] for child in image.get("children", {}).values())
        for name in all_inputs:
            destination = self.retained_inputs / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            if name == profile_path(self.profile):
                destination.write_bytes(self.profile_bytes)
            else:
                source = source_input(self.profile, ROOT, name, self.profile["inputs"][name]) if name in self.profile["inputs"] else ROOT / name
                shutil.copyfile(source, destination)
        # Current capture code is distinct from the original lock's historical input subject.
        for name in tools:
            destination = self.output / "execution-tools" / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT / "tools" / name, destination)

    def redact(self, text):
        for value in sorted(self.redactions, key=len, reverse=True):
            if value:
                text = text.replace(value, "<redacted-disposable-credential>")
        text = re.sub(r"-----BEGIN [^-]*PRIVATE KEY-----.*?-----END [^-]*PRIVATE KEY-----", "<redacted-key>", text, flags=re.S)
        return text

    def command(self, argv, *, check=True, timeout=60, env=None, retain_transform=None):
        started = utc()
        interrupted = None
        try:
            result = subprocess.run(list(map(str, argv)), stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, timeout=timeout, env=env)
            code, output = result.returncode, result.stdout
        except (subprocess.TimeoutExpired, OSError) as error:
            code, output = 124, str(error)
        except KeyboardInterrupt as error:
            code, output, interrupted = 130, "", error
        retained = output
        if retain_transform:
            # Raw unrelated specifications never enter receipts or exception text,
            # including unsuccessful, malformed and interrupted inspections.
            retained = "inspection-sha256:" + hashlib.sha256(output.encode()).hexdigest()
            if code == 0:
                try:
                    retained = retain_transform(output)
                except KeyboardInterrupt as error:
                    code, interrupted = 130, error
                except Exception:
                    code = 65
        self.receipts.append({"argv": [self.redact(str(x)) for x in argv], "startedUtc": started, "endedUtc": utc(), "exitCode": code, "output": self.redact(retained)})
        if interrupted is not None:
            raise interrupted
        if check and code != 0:
            raise RuntimeError(f"command {argv[0]} exited {code}: {self.redact(retained)[-800:]}")
        return code, output

    def request(self, url, data=None, *, token=None, timeout=3, context=None, method=None):
        headers = {"Content-Type": "application/cloudevents+json" if "/publish/" in url else "application/json"}
        if token:
            headers["X-Vault-Token"] = token
        req = urllib.request.Request(url, data=None if data is None else json.dumps(data).encode(), headers=headers, method=method)
        started = utc()
        elapsed_start = time.monotonic()
        try:
            with urllib.request.urlopen(req, timeout=timeout, context=context) as response:
                status, body = response.status, response.read().decode()
        except urllib.error.HTTPError as error:
            status, body = error.code, error.read().decode()
        except (OSError, TimeoutError) as error:
            status, body = 599, self.redact(str(error))
        confidential = token or "/sys/init" in url or "/sys/unseal" in url
        receipt = {"argv": ["HTTP", method or ("POST" if data is not None else "GET"), url], "startedUtc": started, "endedUtc": utc(), "elapsedSeconds": time.monotonic() - elapsed_start, "exitCode": 0 if status < 400 else 1, "httpStatus": status, "output": self.redact(body) if not confidential else "<secret-administration-response-omitted>"}
        if "/publish/" in url:
            receipt["input"] = data
        self.receipts.append(receipt)
        try:
            payload = json.loads(body)
        except json.JSONDecodeError:
            payload = {"body": body}
        return status, payload

    def wait(self, predicate, timeout=45):
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            value = predicate()
            if value:
                return value
            time.sleep(0.2)
        raise TimeoutError("bounded readiness/readback condition not met")

    def docker(self, *argv, **kwargs):
        if self.docker_owner is None:
            raise ValueError("Docker custody is unavailable; resource operations refused")
        if list(argv[:1]) in (['create'], ['run']) or list(argv[:2]) in (['container', 'create'], ['container', 'run'], ['volume', 'create'], ['network', 'create']):
            journal, token = resource_journal(self, self.private / 'owner-resources.json')
            self.resource_journal = journal
            def invoke(arguments):
                code, output = self.docker_owner.run(*arguments, check=False, **{key: value for key, value in kwargs.items() if key != 'check'})
                return subprocess.CompletedProcess(arguments, code, output, '')
            result = child_docker(argv, invoke, journal, self.run_id, internal=True, custody=self.docker_owner.custody(), supervisor_token=token)
            if kwargs.get('check', True) and result.returncode: raise RuntimeError('owned Docker creation failed')
            return result.returncode, result.stdout
        return self.docker_owner.run(*argv, **kwargs)

    def container(self, suffix, image, arguments=(), options=(), env=None):
        name = self.run_id + "-" + suffix
        cidfile = self.private / (suffix + ".cid")
        self.containers.append(cidfile)
        self.docker("run", "-d", "--cidfile", cidfile, "--name", name, "--label", "hexalith.qualification=" + self.run_id,
                    *options, image, *arguments, env=env, timeout=180)
        return cidfile.read_text().strip()

    def process(self, argv, env=None):
        started = utc()
        log = self.private / ("process-" + secrets.token_hex(4) + ".log")
        with log.open("w") as stream:
            process = subprocess.Popen(list(map(str, argv)), stdout=stream, stderr=subprocess.STDOUT, env=env)
        self.processes.append((process, argv, started, log))
        name = Path(argv[0]).name
        if name in self.identities.get('controlPlane', {}):
            self.receipts.append({'argv': [self.redact(str(value)) for value in argv], 'startedUtc': started,
                'endedUtc': utc(), 'exitCode': 0, 'output': '', 'processId': process.pid, 'event': 'native-launch'})
            self.identities['controlPlane'][name]['launchReceipt'] = len(self.receipts) - 1
        return process

    def stop(self, process):
        if process and process.poll() is None:
            process.terminate()
            try:
                process.wait(timeout=10)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait(timeout=5)

    def inventory(self):
        # Capture every pre-existing container, network and volume specification.
        # Raw credentials stay private; retained receipts contain only hashes.
        result, observations = {}, {}
        for kind, listing in (("container", ("ps", "-aq", "--no-trunc")),
                              ("network", ("network", "ls", "-q", "--no-trunc")),
                              ("volume", ("volume", "ls", "-q"))):
            _, output = self.docker(*listing)
            observations[kind] = {'listingReceipt': len(self.receipts) - 1, 'inspectionReceipt': None}
            ids = output.split()
            if not ids: continue
            def hashed(raw):
                rows = {}
                for value in json.loads(raw):
                    identity = value.get("Id", value["Name"])
                    if kind == "container":
                        specification = {key: value[key] for key in ("Name", "Config", "HostConfig", "Mounts")}
                    else:
                        specification = {key: item for key, item in value.items() if key not in ("Containers", "UsageData", "Status")}
                    rows[kind + ":" + identity] = hashlib.sha256(json.dumps(specification, sort_keys=True).encode()).hexdigest()
                return json.dumps(rows, sort_keys=True)
            _, output = self.docker("inspect", "--type", kind, *ids, retain_transform=hashed)
            rows = json.loads(hashed(output))
            observations[kind]['inspectionReceipt'] = len(self.receipts) - 1
            result.update(rows)
        phase = 'after' if getattr(self, '_inventory_captured', False) else 'before'
        self._inventory_captured = True
        self.receipts.append({'argv': ['WORKSPACE', 'inventory', phase], 'startedUtc': utc(), 'endedUtc': utc(),
            'exitCode': 0, 'output': json.dumps(result, sort_keys=True), 'resourceObservations': observations})
        self.identities.setdefault('workspaceInventories', {})[phase] = len(self.receipts) - 1
        return result

    def extract_control(self, name):
        container = self.run_id + "-" + name
        cidfile = self.private / (name + "-extract.cid")
        self.containers.append(cidfile)
        image = image_reference(self.profile, name)
        self.docker("create", "--cidfile", cidfile, "--name", container, "--label", "hexalith.qualification=" + self.run_id, image, "./" + name)
        creation = next(index for index in reversed(range(len(self.receipts))) if self.receipts[index]['argv'][:2] == ['docker', 'create'])
        binary = self.private / name
        self.docker("cp", cidfile.read_text().strip() + ":/" + name, str(binary))
        extraction = len(self.receipts) - 1
        binary.chmod(0o755)
        expected = control_binary_sha(self.profile, name)
        if expected is not None and digest(binary) != expected:
            raise ValueError("extracted control-plane executable identity mismatch")
        self.receipts.append({'argv': ['SHA256', str(binary)], 'startedUtc': utc(), 'endedUtc': utc(), 'exitCode': 0, 'output': digest(binary)})
        self.identities.setdefault("controlPlane", {})[name] = {"image": image, "binarySha256": digest(binary),
            'creationReceipt': creation, 'extractionReceipt': extraction, 'hashReceipt': len(self.receipts) - 1}
        return binary

    def published_port(self, container, internal_port):
        _, output = self.docker("inspect", "--format", '{{(index (index .NetworkSettings.Ports "' + str(internal_port) + '/tcp") 0).HostPort}}', container)
        return int(output.strip())

    def broker_ready(self):
        if self.broker == "rabbitmq":
            self.wait(lambda: self.docker("exec", "--user", "rabbitmq", self.broker_container,
                                        "rabbitmq-diagnostics", "-q", "check_running", check=False)[0] == 0,
                      timeout=90)
        elif profile_diagnostic_version(self.profile) == 3:
            def both_brokers_ready():
                if self.kafka("kafka-topics.sh", "--list", check=False)[0] != 0:
                    return False
                code, output = self.kafka("kafka-broker-api-versions.sh", check=False)
                return code == 0 and "(id: 1 " in output and "(id: 2 " in output
            self.wait(both_brokers_ready, timeout=90)
        else:
            self.wait(lambda: self.kafka("kafka-topics.sh", "--list", check=False)[0] == 0, timeout=90)

    def refresh_forwarder(self, suffix=None, container=None, internal_port=None):
        target = self.private / ((suffix or self.broker) + "-forward-target")
        temporary = target.with_suffix(".new")
        temporary.write_text(str(self.published_port(container or self.broker_container, internal_port or self.broker_internal_port)))
        temporary.replace(target)
        return target

    def restart_broker(self):
        self.docker("restart", self.broker_container, timeout=90)
        receipt = len(self.receipts) - 1
        self.refresh_forwarder()
        self.broker_ready()
        return receipt

    def recover(self):
        """Restore owned hosts after a failed vector without hiding its outcome."""
        self.docker("unpause", self.broker_container, check=False)
        if getattr(self, "kafka_follower_container", None):
            code, _ = self.docker("start", self.kafka_follower_container, check=False)
            if code == 0 and getattr(self, "broker2_port", None):
                self.refresh_forwarder("kafka-2", self.kafka_follower_container, self.broker2_port)
        self.refresh_forwarder()
        self.broker_ready()
        self.stop(self.consumer)
        self.stop(self.publisher)
        if self.app.poll() is not None:
            self.start_app()
        self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
        self.publisher, self.publisher_url = self.sidecar("qualification-publisher", self.app_port)

    def prepare(self):
        validate_profile(self.profile, ROOT)
        if self.profile.get("captureAdmission") == "blocked":
            raise ValueError(CAPTURE_BLOCKED)
        owner = ExclusiveDocker(self.command, self.args.exclusive_worker)
        self.docker_owner = owner
        owner.capture()
        self.context = owner.endpoint
        self.identities["dockerCustody"] = {"exclusive": True, "endpoint": owner.endpoint,
            "daemonId": owner.daemon_id, "socketIdentity": owner.socket_identity, "workerId": owner.worker_id}
        self.before = self.inventory()
        write_json(self.output / "workspace-before.json", self.before)
        write_json(self.output / 'commands.json', self.receipts)
        write_json(self.output / 'execution-identities.json', self.identities)
        daprd = Path(os.environ.get("QUALIFICATION_DAPRD", str(Path.home() / ".dapr/bin/daprd"))).resolve()
        cli = Path(shutil.which("dapr") or "/missing-dapr")
        if digest(daprd) != self.profile["runtime"]["binarySha256"] or digest(cli) != self.profile["runtime"]["cliSha256"]:
            raise ValueError("daprd/CLI binary hash differs from runtime-lock.json")
        self.daprd = daprd
        if getattr(self, "platform_configuration", None) is not None:
            self.identities["daprdExecutable"] = {"path": str(daprd), "hashReceipt": len(self.receipts)}
            self.receipts.append({"argv": ["SHA256", str(daprd)], "startedUtc": utc(), "endedUtc": utc(),
                "exitCode": 0, "output": digest(daprd)})
        self.command([str(daprd), "--version"])
        self.command([str(cli), "--version"])
        self.identities.update({"preflightPassed": True, "daprdSha256": digest(daprd), "cliSha256": digest(cli), "dockerEndpoint": owner.endpoint})
        for name in ["placement", "scheduler", *profile_brokers(self.profile), "openbao"]:
            self.docker("pull", image_reference(self.profile, name), timeout=180)
        self.certificates()
        self.openbao()
        placement_port, scheduler_port = port(), port()
        self.placement = f"127.0.0.1:{placement_port}"
        self.scheduler = f"127.0.0.1:{scheduler_port}"
        placement_health, scheduler_health = port(), port()
        scheduler_data = self.private / "scheduler-data"
        scheduler_data.mkdir(mode=0o777)
        scheduler_data.chmod(0o777)
        self.process([self.extract_control("placement"), "--port", str(placement_port), "--healthz-port", str(placement_health), "--metrics-port", str(port())])
        self.process([self.extract_control("scheduler"), "--port", str(scheduler_port), "--etcd-data-dir", str(scheduler_data), "--etcd-client-port", str(port()), "--etcd-initial-cluster", "dapr-scheduler-server-0=http://127.0.0.1:" + str(port()), "--healthz-port", str(scheduler_health), "--metrics-port", str(port())])
        self.wait(lambda: self.request(f"http://127.0.0.1:{placement_health}/healthz")[0] in (200, 204))
        self.wait(lambda: self.request(f"http://127.0.0.1:{scheduler_health}/healthz")[0] in (200, 204))

    def certificates(self):
        self.command(["openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-keyout", self.private / "ca.key", "-out", self.private / "ca.crt", "-days", "2", "-subj", "/CN=story-3-21-disposable-ca", "-addext", "basicConstraints=critical,CA:TRUE", "-addext", "keyUsage=critical,keyCertSign,cRLSign"])
        san = "DNS:localhost,DNS:kafka-1,DNS:kafka-2,IP:127.0.0.1" if profile_diagnostic_version(self.profile) == 3 else "DNS:localhost,IP:127.0.0.1"
        self.private.joinpath("extensions.cnf").write_text(f"basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nsubjectAltName={san}\nextendedKeyUsage=serverAuth,clientAuth\n")
        for name in ("server", "client", "rotated", "admin"):
            self.command(["openssl", "req", "-newkey", "rsa:2048", "-nodes", "-keyout", self.private / f"{name}.key", "-out", self.private / f"{name}.csr", "-subj", "/CN=" + ("localhost" if name == "server" else name)])
            self.command(["openssl", "x509", "-req", "-in", self.private / f"{name}.csr", "-CA", self.private / "ca.crt", "-CAkey", self.private / "ca.key", "-CAcreateserial", "-out", self.private / f"{name}.crt", "-days", "2", "-extfile", self.private / "extensions.cnf"])
            self.redactions.append((self.private / f"{name}.key").read_text())
        self.ssl = ssl.create_default_context(cafile=str(self.private / "ca.crt"))
        for file in self.private.glob("*"):
            file.chmod(0o644)  # private parent remains 0700; container service users can read mounts.

    def bao(self, path, data=None, token=None, method=None):
        status, body = self.request(self.bao_url + "/v1/" + path, data, token=token or self.root_token, context=self.ssl, method=method)
        if status >= 400:
            raise RuntimeError(f"OpenBao administration {path}: HTTP {status}")
        return body

    def openbao(self):
        bao_port = port()
        self.bao_url = f"https://127.0.0.1:{bao_port}"
        config = 'disable_mlock = true\nstorage "file" { path = "/data" }\nlistener "tcp" {\n address = "0.0.0.0:8200"\n tls_cert_file = "/work/server.crt"\n tls_key_file = "/work/server.key"\n}\n'
        (self.private / "bao.hcl").write_text(config)
        data = self.private / "bao-data"
        data.mkdir(mode=0o777)
        data.chmod(0o777)
        # The image runs as openbao; unused image volumes become root-owned tmpfs.
        # Its supported switch avoids chown there while /data remains our bind.
        container = self.container("openbao", image_reference(self.profile, "openbao"),
                       ["server", "-config=/work/bao.hcl"],
                       ["--cap-add=IPC_LOCK", "-e", "SKIP_CHOWN=1", "-p", "127.0.0.1::8200", "-v", f"{self.private}:/work:ro", "-v", f"{data}:/data"])
        self.bao_url = f"https://127.0.0.1:{self.published_port(container, 8200)}"
        self.wait(lambda: self.request(self.bao_url + "/v1/sys/health", context=self.ssl)[0] == 501)
        status, initialized = self.request(self.bao_url + "/v1/sys/init", {"secret_shares": 1, "secret_threshold": 1}, context=self.ssl, method="PUT")
        if status != 200:
            raise RuntimeError("disposable OpenBao initialization failed")
        self.root_token = initialized["root_token"]
        self.redactions.extend([self.root_token, *initialized["keys"], *initialized["keys_base64"]])
        self.bao("sys/unseal", {"key": initialized["keys_base64"][0]})
        self.bao("sys/mounts/secret", {"type": "kv", "options": {"version": "2"}})
        policy = 'path "secret/data/dapr/qualification-*" { capabilities = ["read"] }'
        self.bao("sys/policies/acl/qualification", {"policy": policy})
        response = self.bao("auth/token/create", {"policies": ["qualification"], "no_default_policy": True, "ttl": "1h"})
        self.token = response["auth"]["client_token"]
        self.redactions.append(self.token)
        (self.private / "bao.token").write_text(self.token)
        (self.private / "bao.token").chmod(0o644)

    def start_broker(self, broker):
        self.broker = broker
        self.broker_port = port()
        self.broker_dir = self.private / broker
        self.broker_dir.mkdir()
        self.broker_dir.chmod(0o777)
        self.password = secrets.token_urlsafe(24)
        self.redactions.append(self.password)
        if broker == "rabbitmq":
            self.broker_internal_port = 5671
            config = "listeners.tcp = none\nlisteners.ssl.default = 5671\nssl_options.cacertfile = /work/ca.crt\nssl_options.certfile = /work/server.crt\nssl_options.keyfile = /work/server.key\nssl_options.verify = verify_peer\nssl_options.fail_if_no_peer_cert = true\n"
            (self.private / "rabbitmq.conf").write_text(config)
            env = {**os.environ, "RABBITMQ_DEFAULT_USER": "qualification", "RABBITMQ_DEFAULT_PASS": self.password, "ERL_EPMD_PORT": str(port()), "RABBITMQ_DIST_PORT": str(port())}
            self.broker_container = self.container(broker, image_reference(self.profile, broker), options=["-p", "127.0.0.1::5671", "-v", f"{self.private}:/work:ro", "-v", f"{self.private}/rabbitmq.conf:/etc/rabbitmq/rabbitmq.conf:ro", "-v", f"{self.broker_dir}:/var/lib/rabbitmq", "-e", "RABBITMQ_DEFAULT_USER", "-e", "RABBITMQ_DEFAULT_PASS", "-e", "ERL_EPMD_PORT", "-e", "RABBITMQ_DIST_PORT"], env=env)
            self.broker_ready()
            # Explicit exact-name grants; no unrestricted default application user.
            exact_resources = self.profile["topics"] + ["qualification-consumer-" + topic for topic in self.profile["topics"]]
            grant = "^(" + "|".join(re.escape(name) for name in exact_resources) + ")$"
            self.docker("exec", self.broker_container, "rabbitmqctl", "set_permissions", "qualification", grant, grant, grant)
            pattern = PRESSURE_PATTERN if candidate_evidence(self.profile) else "^qualification[.].*backpressure.*"
            self.docker("exec", self.broker_container, "rabbitmqctl", "set_policy", PRESSURE_POLICY, pattern,
                        json.dumps(PRESSURE_DEFINITION), "--apply-to", "queues")
            self.pressure_policy_receipt = len(self.receipts) - 1
            self.broker_secret = {"connectionString": f"amqps://qualification:{self.password}@127.0.0.1:{self.broker_port}/%2F"}
        elif profile_diagnostic_version(self.profile) == 3:
            self.broker_internal_port = self.broker_port
            used_ports = {self.broker_port}
            def unique_port():
                candidate = port()
                while candidate in used_ports:
                    candidate = port()
                used_ports.add(candidate)
                return candidate
            self.broker2_port = unique_port()
            self.kafka_internal_port = unique_port()
            controller_port = unique_port()
            self.broker2_dir = self.private / "kafka-2"
            self.broker2_dir.mkdir()
            self.broker2_dir.chmod(0o777)
            self.kafka_network = self.run_id + "-kafka-net"
            self.networks.append(self.kafka_network)
            _, net_out = self.docker("network", "create", self.kafka_network)
            net_id = net_out.strip()
            if not re.fullmatch(r"[a-f0-9]{64}", net_id):
                _, inspected = self.docker("network", "inspect", "--format", "{{.Id}}", self.kafka_network)
                net_id = inspected.strip()
            if not re.fullmatch(r"[a-f0-9]{64}", net_id):
                raise RuntimeError("owned Kafka Docker network creation did not return a 64-hex network ID")
            self.kafka_network_id = net_id
            self.networks[-1] = self.kafka_network_id
            self.kafka_cluster_config(controller_port)
            self.broker_container = self.container(
                broker, image_reference(self.profile, broker), ["/bin/bash", "-ec", KAFKA_STARTUP],
                ["--network", self.kafka_network, "--network-alias", "kafka-1",
                 "-p", f"127.0.0.1::{self.broker_internal_port}",
                 "-v", f"{self.private}:/work:ro", "-v", f"{self.broker_dir}:/var/lib/kafka/data"],
            )
            self.kafka_follower_container = self.container(
                "kafka-2", image_reference(self.profile, broker), ["/bin/bash", "-ec", KAFKA_FOLLOWER_STARTUP],
                ["--network", self.kafka_network, "--network-alias", "kafka-2",
                 "-p", f"127.0.0.1::{self.broker2_port}",
                 "-v", f"{self.private}:/work:ro", "-v", f"{self.broker2_dir}:/var/lib/kafka/data"],
            )
            self.broker_ready()
            self.kafka_topics()
            target2 = self.refresh_forwarder("kafka-2", self.kafka_follower_container, self.broker2_port)
            proxy2 = self.process([sys.executable, self.retained_inputs / "tools/dapr_qualification_tcp_proxy.py",
                                   "--port", str(self.broker2_port), "--target-file", target2])
            self.wait(lambda: proxy2.poll() is None and self.tcp_ready(self.broker2_port))
            self.broker_secret = {"brokers": f"127.0.0.1:{self.broker_port},127.0.0.1:{self.broker2_port}"}
        else:
            self.broker_internal_port = self.broker_port
            self.kafka_config()
            self.broker_container = self.container(broker, image_reference(self.profile, broker), ["/bin/bash", "-ec", KAFKA_STARTUP], ["-p", f"127.0.0.1::{self.broker_internal_port}", "-v", f"{self.private}:/work:ro", "-v", f"{self.broker_dir}:/var/lib/kafka/data"])
            self.broker_ready()
            self.kafka_topics()
            self.broker_secret = {"brokers": f"127.0.0.1:{self.broker_port}"}
        target = self.refresh_forwarder()
        proxy = self.process([sys.executable, self.retained_inputs / "tools/dapr_qualification_tcp_proxy.py",
                              "--port", str(self.broker_port), "--target-file", target])
        self.wait(lambda: proxy.poll() is None and self.tcp_ready(self.broker_port))
        self.broker_secret.update({"caCert": (self.private / "ca.crt").read_text(), "clientCert": (self.private / "client.crt").read_text(), "clientKey": (self.private / "client.key").read_text()})
        secret_response = self.bao("secret/data/dapr/qualification-" + broker, {"data": self.broker_secret})
        self.broker_secret_version = (secret_response.get("data") or {}).get("version") if isinstance(secret_response, dict) else None
        self.broker_identity = json.loads(self.docker("inspect", self.broker_container)[1])[0]
        image_identity = {"containerId": self.broker_identity["Id"], "imageId": self.broker_identity["Image"], "requestedImage": self.broker_identity["Config"]["Image"], "kind": "disposable-broker-container"}
        if broker == "kafka" and profile_diagnostic_version(self.profile) == 3:
            follower_identity = json.loads(self.docker("inspect", self.kafka_follower_container)[1])[0]
            image_identity["follower"] = {
                "containerId": follower_identity["Id"],
                "imageId": follower_identity["Image"],
                "requestedImage": follower_identity["Config"]["Image"],
                "kind": "disposable-broker-follower-container",
            }
            image_identity["network"] = {"name": self.kafka_network, "id": self.kafka_network_id}
        write_json(self.output / broker / "image-identity.json", image_identity)

    @staticmethod
    def tcp_ready(number):
        try:
            with socket.create_connection(("127.0.0.1", number), timeout=1):
                return True
        except OSError:
            return False

    def kafka_config(self):
        def pem(name):
            return (self.private / name).read_text().replace("\n", "\\n")
        controller = port()
        config = {"process.roles": "broker,controller", "node.id": "1", "controller.quorum.voters": f"1@127.0.0.1:{controller}", "controller.listener.names": "CONTROLLER", "listeners": f"SSL://0.0.0.0:{self.broker_port},CONTROLLER://127.0.0.1:{controller}", "advertised.listeners": f"SSL://127.0.0.1:{self.broker_port}", "listener.security.protocol.map": "SSL:SSL,CONTROLLER:SSL", "inter.broker.listener.name": "SSL", "log.dirs": "/var/lib/kafka/data", "offsets.topic.replication.factor": "1", "transaction.state.log.replication.factor": "1", "transaction.state.log.min.isr": "1", "group.initial.rebalance.delay.ms": "0", "auto.create.topics.enable": "false", "ssl.keystore.type": "PEM", "ssl.keystore.key": pem("server.key"), "ssl.keystore.certificate.chain": pem("server.crt"), "ssl.truststore.type": "PEM", "ssl.truststore.certificates": pem("ca.crt"), "ssl.client.auth": "required", "authorizer.class.name": "org.apache.kafka.metadata.authorizer.StandardAuthorizer", "super.users": "User:CN=localhost;User:CN=admin", "allow.everyone.if.no.acl.found": "false", "log.retention.check.interval.ms": "1000"}
        if getattr(self, "platform_configuration", None) is not None:
            config = kafka_settings(self.broker_port, controller, self.platform_configuration, pem)
        (self.private / "kafka.properties").write_text("\n".join(f"{k}={v}" for k, v in config.items()) + "\n")
        if getattr(self, "platform_configuration", None) is not None:
            raw_bytes = (self.private / "kafka.properties").read_bytes()
            sanitized = sanitize_kafka_properties(raw_bytes)
            raw_sha256 = hashlib.sha256(raw_bytes).hexdigest()
            retained_name = "kafka/effective-inputs/kafka.properties"
            retained = self.output / retained_name
            retained.parent.mkdir(parents=True, exist_ok=True)
            retained.write_bytes(sanitized)
            hash_receipt = len(self.receipts)
            self.receipts.append({"argv": ["SHA256", str(self.private / "kafka.properties")], "startedUtc": utc(),
                "endedUtc": utc(), "exitCode": 0, "output": raw_sha256})
            sanitization_receipt = len(self.receipts)
            self.receipts.append({"argv": ["SANITIZE", "kafka-properties", str(self.private / "kafka.properties")],
                "startedUtc": utc(), "endedUtc": utc(), "exitCode": 0,
                "output": json.dumps({"rawSha256": raw_sha256, "sanitizedSha256": digest(retained)}, sort_keys=True)})
            self.retain_rendered({"kind": "kafka", "hashReceipt": hash_receipt, "sanitizationReceipt": sanitization_receipt, "path": retained_name, "rawPath": str(self.private / "kafka.properties"),
                "privateRoot": str(self.private), "brokerPort": self.broker_port, "controllerPort": controller,
                "rawSha256": raw_sha256, "sha256": digest(retained)})
        client = {"security.protocol": "SSL", "ssl.keystore.type": "PEM", "ssl.keystore.key": pem("admin.key"), "ssl.keystore.certificate.chain": pem("admin.crt"), "ssl.truststore.type": "PEM", "ssl.truststore.certificates": pem("ca.crt")}
        (self.private / "admin.properties").write_text("\n".join(f"{k}={v}" for k, v in client.items()) + "\n")

    def kafka_cluster_config(self, controller):
        def pem(name):
            return (self.private / name).read_text().replace("\n", "\\n")
        nodes = (
            (1, self.broker_port, "kafka.properties", "kafka-1"),
            (2, self.broker2_port, "kafka-2.properties", "kafka-2"),
        )
        for node_id, ext_port, filename, alias in nodes:
            config = kafka_cluster_settings(
                node_id, ext_port, self.kafka_internal_port, controller, self.platform_configuration, pem)
            prop_file = self.private / filename
            prop_file.write_text("\n".join(f"{k}={v}" for k, v in config.items()) + "\n")
            raw_bytes = prop_file.read_bytes()
            sanitized = sanitize_kafka_properties(raw_bytes)
            raw_sha256 = hashlib.sha256(raw_bytes).hexdigest()
            retained_name = "kafka/effective-inputs/" + filename
            retained = self.output / retained_name
            retained.parent.mkdir(parents=True, exist_ok=True)
            retained.write_bytes(sanitized)
            hash_receipt = len(self.receipts)
            self.receipts.append({"argv": ["SHA256", str(prop_file)], "startedUtc": utc(),
                "endedUtc": utc(), "exitCode": 0, "output": raw_sha256})
            sanitization_receipt = len(self.receipts)
            self.receipts.append({"argv": ["SANITIZE", "kafka-properties", str(prop_file)],
                "startedUtc": utc(), "endedUtc": utc(), "exitCode": 0,
                "output": json.dumps({"rawSha256": raw_sha256, "sanitizedSha256": digest(retained)}, sort_keys=True)})
            self.retain_rendered({
                "kind": "kafka", "nodeId": node_id, "networkName": self.kafka_network, "networkAlias": alias,
                "hashReceipt": hash_receipt, "sanitizationReceipt": sanitization_receipt,
                "path": retained_name, "rawPath": str(prop_file), "privateRoot": str(self.private),
                "brokerPort": ext_port, "internalPort": self.kafka_internal_port, "controllerPort": controller,
                "rawSha256": raw_sha256, "sha256": digest(retained),
            })
        client = {"security.protocol": "SSL", "ssl.keystore.type": "PEM", "ssl.keystore.key": pem("admin.key"), "ssl.keystore.certificate.chain": pem("admin.crt"), "ssl.truststore.type": "PEM", "ssl.truststore.certificates": pem("ca.crt")}
        (self.private / "admin.properties").write_text("\n".join(f"{k}={v}" for k, v in client.items()) + "\n")

    def kafka_topics(self):
        """Create every bound topic and its exact ACLs; the missing-binding topic stays absent.

        The pressure vector keeps its consumer stopped through eight throttled publishes (up to
        8 x 12 s) and native offset diagnostics. In candidate-01 attempt 2 a 60 s retention deleted
        both acknowledged records before the consumer restarted, so that topic never expires by time.
        """
        two_broker = profile_diagnostic_version(self.profile) == 3
        for topic in self.profile["topics"]:
            if topic != "qualification.missing-binding":
                retention = "retention.ms=-1" if topic == "qualification.backpressure" else "retention.ms=60000"
                if two_broker:
                    assignment = "1:2" if topic == "qualification.backpressure" else "1"
                    self.kafka("kafka-topics.sh", "--create", "--topic", topic, "--replica-assignment", assignment, "--config", retention, "--config", "segment.ms=1000")
                else:
                    self.kafka("kafka-topics.sh", "--create", "--topic", topic, "--partitions", "1", "--replication-factor", "1", "--config", retention, "--config", "segment.ms=1000")
                self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=client", "--operation", "Read", "--operation", "Write", "--operation", "Describe", "--topic", topic)
        self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=client", "--operation", "Read", "--group", "qualification-consumer")

    def kafka(self, script, *arguments, check=True):
        bootstrap = f"kafka-1:{self.kafka_internal_port}" if profile_diagnostic_version(self.profile) == 3 else f"127.0.0.1:{self.broker_port}"
        return self.docker("exec", self.broker_container, "/opt/kafka/bin/" + script, "--bootstrap-server", bootstrap, "--command-config", "/work/admin.properties", *arguments, check=check)

    def components(self, role, mutation=None):
        path = self.private / (self.broker + "-" + role + "-" + secrets.token_hex(4))
        path.mkdir()
        source = (self.retained_inputs / "deploy/dapr/qualification" / (self.broker + ".yaml")).read_text()
        if getattr(self, "platform_configuration", None) is not None:
            source = component_source(source, self.broker, self.platform_configuration)
        if mutation == "missing-secret":
            source = source.replace("name: qualification-" + self.broker + ",", "name: qualification-absent,")
        if self.broker == "kafka" and getattr(self, "kafka_group", None):
            source = source.replace("value: qualification-consumer}", "value: " + self.kafka_group + "}")
        (path / "pubsub.yaml").write_text(source)
        openbao = {"apiVersion": "dapr.io/v1alpha1", "kind": "Component", "metadata": {"name": "openbao"}, "spec": {"type": "secretstores.hashicorp.vault", "version": "v1", "metadata": [{"name": "vaultAddr", "value": self.bao_url}, {"name": "vaultTokenMountPath", "value": str(self.private / "bao.token")}, {"name": "caCert", "value": str(self.private / "ca.crt")}, {"name": "skipVerify", "value": "false"}, {"name": "vaultKVPrefix", "value": "dapr"}, {"name": "vaultValueType", "value": "map"}]}, "scopes": ["qualification-publisher", "qualification-consumer"]}
        if mutation == "tls-negative":
            openbao["spec"]["metadata"] = [{**x, "value": "wrong-host.invalid"} if x["name"] == "tlsServerName" else x for x in openbao["spec"]["metadata"]]
            openbao["spec"]["metadata"].append({"name": "tlsServerName", "value": "wrong-host.invalid"})
        write_json(path / "openbao.yaml", openbao)
        for index, subscription in enumerate((self.retained_inputs / "deploy/dapr/qualification/subscriptions.yaml").read_text().split("\n---\n")):
            (path / f"subscription-{index}.yaml").write_text(subscription)
        config = {"apiVersion": "dapr.io/v1alpha1", "kind": "Configuration", "metadata": {"name": "qualification"}, "spec": {"secrets": {"scopes": [{"storeName": "openbao", "defaultAccess": "deny", "allowedSecrets": ["qualification-" + self.broker]}]}}}
        write_json(path / "config.yaml", config)
        if role == "qualification-consumer":
            write_json(path / "state.yaml", {"apiVersion": "dapr.io/v1alpha1", "kind": "Component", "metadata": {"name": "qualification-state"}, "spec": {"type": "state.sqlite", "version": "v1", "metadata": [{"name": "connectionString", "value": str(self.private / (self.broker + "-effects.sqlite"))}]}, "scopes": ["qualification-consumer"]})
        resiliency = {
            "apiVersion": "dapr.io/v1alpha1", "kind": "Resiliency", "metadata": {"name": "qualification"},
            "spec": {
                "policies": {"retries": {"bounded": {"policy": "constant", "duration": "200ms", "maxRetries": 2}}, "timeouts": {"bounded": "3s"}},
                "targets": {"components": {"pubsub": {"inbound": {"retry": "bounded", "timeout": "bounded"}, "outbound": {"retry": "bounded", "timeout": "bounded"}}}},
            },
        }
        if getattr(self, "platform_configuration", None) is not None:
            apply_resiliency(resiliency, self.broker, self.platform_configuration)
        write_json(path / "resiliency.yaml", resiliency)
        retained = self.output / self.broker / "loaded-inputs" / path.name
        shutil.copytree(path, retained)
        if getattr(self, "platform_configuration", None) is not None:
            self.retain_rendered({"kind": "components", "broker": self.broker, "role": role, "mutation": mutation,
                "kafkaGroup": getattr(self, "kafka_group", None), "privateRoot": str(self.private), "baoUrl": self.bao_url,
                "resourcePath": str(path), "path": str(retained.relative_to(self.output)),
                "files": {item.name: digest(item) for item in sorted(retained.iterdir())}})
        return path

    def retain_rendered(self, row):
        row["renderReceipt"] = len(self.receipts)
        self.receipts.append({"argv": ["CONFIGURATION", "render", row["kind"]], "startedUtc": utc(), "endedUtc": utc(),
            "exitCode": 0, "output": json.dumps(row, sort_keys=True)})
        self.rendered_inputs.append(row)
        write_json(self.output / RENDERED_PATH, self.rendered_inputs)

    def sidecar(self, role, app_port, mutation=None, ready=True):
        http_port, grpc_port, internal_port = port(), port(), port()
        path = self.components(role, mutation)
        process = self.process([self.daprd, "--app-id", role, "--app-port", str(app_port), "--app-channel-address", "127.0.0.1", "--dapr-http-port", str(http_port), "--dapr-grpc-port", str(grpc_port), "--dapr-internal-grpc-port", str(internal_port), "--metrics-port", str(port()), "--resources-path", path, "--config", path / "config.yaml", "--placement-host-address", self.placement, "--scheduler-host-address", self.scheduler, "--dapr-listen-addresses", "127.0.0.1"], env={**os.environ, "APP_API_TOKEN": self.app_token})
        endpoint = f"http://127.0.0.1:{http_port}"
        if role == "qualification-consumer":
            self.store.joinpath("state-endpoint").write_text(endpoint)
        if ready:
            def healthy():
                if process.poll() is not None:
                    raise RuntimeError("sidecar exited during readiness; inspect retained process log")
                return self.request(endpoint + "/v1.0/healthz")[0] == 204
            self.wait(healthy)
            status, metadata = self.request(endpoint + "/v1.0/metadata")
            if metadata.get("runtimeVersion") != self.profile["runtime"]["version"]:
                raise RuntimeError("loaded runtimeVersion mismatch")
            components = metadata.get("components", [])
            if role != "qualification-forbidden" and not any(x.get("name") == "pubsub" and x.get("type") == "pubsub." + self.broker and x.get("version") == "v1" for x in components):
                raise RuntimeError("loaded pubsub component identity mismatch")
            write_json(self.output / self.broker / "metadata" / (role + "-" + secrets.token_hex(3) + ".json"), metadata)
        return process, endpoint

    def start_app(self):
        self.store.mkdir(exist_ok=True)
        self.app = self.process([sys.executable, self.retained_inputs / "tools/dapr_broker_probe.py", "--port", str(self.app_port), "--store", self.store], env={**os.environ, "APP_API_TOKEN": self.app_token})
        self.wait(lambda: self.request(self.app_url + "/health")[0] == 200)

    def readback(self):
        status, value = self.request(self.app_url + "/readback")
        if status != 200:
            raise RuntimeError("persisted application HTTP readback unavailable")
        value["commandReceipt"] = len(self.receipts) - 1
        return value

    def count(self, event_id, kind="effect"):
        return sum(x["id"] == event_id and x["kind"] == kind for x in self.readback()["ledger"])

    def publish(self, topic="events", event_id=None, data=None, endpoint=None, ttl=None, timeout=5):
        event_id = event_id or secrets.token_hex(12)
        event = {"specversion": "1.0", "id": event_id, "source": "story-3-21", "type": "qualification", "datacontenttype": "application/json", "data": {"messageId": event_id, **(data or {})}}
        suffix = "?metadata.rawPayload=false" + ("&metadata.ttlInSeconds=" + str(ttl) if ttl else "")
        status, _ = self.request((endpoint or self.publisher_url) + "/v1.0/publish/pubsub/qualification." + topic + suffix, event, timeout=timeout)
        return event_id, status

    def diagnostics(self):
        if self.broker == "rabbitmq":
            code, output = self.docker("exec", self.broker_container, "rabbitmqctl", "list_queues", "name", "durable", "type", "messages_ready", "messages_unacknowledged", "--formatter=json", check=False)
        else:
            code, output = self.kafka("kafka-consumer-groups.sh", "--describe", "--all-groups", check=False)
        return {"kind": "broker-administration-diagnostic", "exitCode": code, "output": self.redact(output), "commandReceipt": len(self.receipts) - 1}

    def binding_inventory(self):
        if self.broker == "rabbitmq":
            _, output = self.docker("exec", self.broker_container, "rabbitmqctl", "list_bindings",
                                    "source_name", "destination_name", "destination_kind", "routing_key", "--formatter=json")
        else:
            _, output = self.kafka("kafka-topics.sh", "--list")
        return len(self.receipts) - 1, missing_binding_absent(self.broker, output)

    def pressure_state(self):
        """Bound native offset/commit snapshots to each phase; these are diagnostics, not Dapr readback."""
        indexes = []
        if self.broker == "kafka":
            for when in ("earliest", "latest"):
                self.kafka("kafka-get-offsets.sh", "--topic", "qualification.backpressure", "--time", when)
                indexes.append(len(self.receipts) - 1)
            self.kafka("kafka-consumer-groups.sh", "--describe", "--group", "qualification-consumer", check=False)
            indexes.append(len(self.receipts) - 1)
        return indexes

    def record_liveness(self, process, http_port, phase):
        alive = process.poll() is None
        self.receipts.append({
            "argv": ["PROCESS", "liveness", "old-publisher", phase],
            "startedUtc": utc(),
            "endedUtc": utc(),
            "exitCode": 0,
            "output": json.dumps({"alive": alive, "httpPort": http_port, "pid": process.pid}, sort_keys=True),
        })
        return len(self.receipts) - 1, alive

    def capture_kafka_authorizer_log(self, source_hint=None):
        """Capture the complete broker authorizer audit log without truncation."""
        if source_hint != "container-stdout":
            code, output = self.docker("exec", self.broker_container, *AUTHORIZER_LOG_FILE_CAPTURE_ARGV, check=False)
            if code == 0:
                return "authorizer-log-file", len(self.receipts) - 1, self.redact(output)
            if source_hint == "authorizer-log-file" or code != 44:
                raise RuntimeError("untruncated broker authorizer log file capture failed")
        code, output = self.docker("logs", self.broker_container, check=False)
        if code != 0:
            raise RuntimeError("untruncated broker authorizer log capture failed")
        return "container-stdout", len(self.receipts) - 1, self.redact(output)

    def reconcile(self, scenario, observation, readback):
        """Use the exact retained readback for all new diagnostic counts and conclusions."""
        version = observation.get("diagnosticVersion")
        if version not in (1, 2, 3) or scenario not in ("secret-rotation", "cancellation-backpressure"):
            return
        if scenario == "secret-rotation":
            request = self.receipts[observation["denialObservation"]["publicationReceipt"]]
            if version in (2, 3):
                pre_id = observation["preRotationMessageId"]
                stale_id = observation["staleMessageId"]
                observation["preRotationEffects"] = sum(row["id"] == pre_id and row["kind"] == "effect" for row in readback["ledger"])
                observation["preRotationReceiptCount"] = sum(row["id"] == pre_id and row["kind"] == "receipt" for row in readback["ledger"])
                observation["newGenerationEffects"] = sum(row["id"] == observation["messageId"] and row["kind"] == "effect" for row in readback["ledger"])
                observation["staleReceiptCount"] = sum(row["id"] == stale_id and row["kind"] == "receipt" for row in readback["ledger"])
                observation["staleEffects"] = sum(row["id"] == stale_id and row["kind"] == "effect" for row in readback["ledger"])
                stale_elapsed = request.get("elapsedSeconds", 999)
                observation["oldGenerationDenied"] = (
                    attributable_denial(self.broker, request)
                    and stale_elapsed <= 5
                    and observation.get("brokerAuditDenyMatched") is True
                    and observation["staleReceiptCount"] == 0
                    and observation["staleEffects"] == 0
                )
                publications = [
                    {"id": pre_id, "status": observation["preRotationPublishStatus"]},
                    {"id": observation["messageId"], "status": observation["newPublishStatus"]},
                    {"id": stale_id, "status": observation["stalePublishStatus"]},
                ]
            else:
                observation["oldGenerationDenied"] = attributable_denial(self.broker, request) and not any(
                    row["id"] == observation["staleMessageId"] and row["kind"] == "effect" for row in readback["ledger"])
                observation["newGenerationEffects"] = sum(row["id"] == observation["messageId"] and row["kind"] == "effect" for row in readback["ledger"])
                publications = [{"id": observation["messageId"], "status": observation["newPublishStatus"]},
                                {"id": observation["staleMessageId"], "status": observation["stalePublishStatus"]}]
        else:
            publications = [*observation["publishResults"], {"id": observation["cancelledMessageId"], "status": 599}]
            observation["acknowledgedLoss"] = sum(row["status"] < 300 and not any(
                item["id"] == row["id"] and item["kind"] == "effect" for item in readback["ledger"]) for row in observation["publishResults"])
            observation["cancelledEffects"] = sum(row["id"] == observation["cancelledMessageId"] and row["kind"] == "effect" for row in readback["ledger"])
            if version in (2, 3):
                fault_ids = {item["id"] for item in observation["faultResults"]}
                rejected = [index for index, row in enumerate(self.receipts)
                            if row.get("input", {}).get("id") in fault_ids
                            and pressure_rejection(self.broker, row, diagnostic_version=version)]
                non_ack_ids = {item["id"] for item in observation["publishResults"] if item["status"] >= 300}
                observation["acknowledgedBeforeCount"] = sum(row["status"] == 204 for row in observation["preFaultResults"])
                observation["acknowledgedAfterCount"] = sum(row["status"] == 204 for row in observation["postFaultResults"])
                observation["acknowledgedCount"] = sum(row["status"] < 300 for row in observation["publishResults"])
                observation["rejectedPersistedEffects"] = sum(
                    item["id"] in non_ack_ids and item["kind"] == "effect" for item in readback["ledger"])
                observation.update(
                    negativeConfirmRejected=bool(rejected) and len(rejected) == len(observation["faultResults"]),
                    rejectedConfirmReceipts=rejected,
                )
            else:
                rejected = [index for index, row in enumerate(self.receipts) if row.get("input", {}).get("id") in {item["id"] for item in observation["publishResults"]} and pressure_rejection(self.broker, row)]
                observation.update(negativeConfirmRejected=bool(rejected), rejectedConfirmReceipts=rejected)
            publications[-1]["status"] = next(row["httpStatus"] for row in reversed(self.receipts) if row.get("input", {}).get("id") == observation["cancelledMessageId"])
        observation["publicationReconciliation"] = reconcile_publications(publications, readback)
        observation["boundedObservationOnly"] = True

    def record(self, broker, scenario, observation, readback=None, diagnostics=None):
        observation.update({"broker": broker, "scenario": scenario})
        path = self.output / broker / scenario
        write_json(path / "observation.json", observation)
        write_json(path / "application-readback.json", readback or {"blockedBy": observation.get("blockedBy", "application evidence unavailable")})
        write_json(path / "broker-diagnostics.json", diagnostics or {"blockedBy": observation.get("blockedBy", "broker diagnostics unavailable")})
        self.packet["brokers"].setdefault(broker, {})[scenario] = {"result": "PASS" if evaluate(scenario, observation) else "FAIL", "observation": str((path / "observation.json").relative_to(self.output)), "applicationReadback": str((path / "application-readback.json").relative_to(self.output)), "brokerDiagnostics": str((path / "broker-diagnostics.json").relative_to(self.output))}
        print(f"{broker}/{scenario}: {self.packet['brokers'][broker][scenario]['result']}" + (" (BLOCKED: " + observation["blockedBy"] + ")" if observation.get("blockedBy") else ""), flush=True)

    def run_broker(self, broker):
        self.start_broker(broker)
        self.app_token = secrets.token_urlsafe(24)
        self.redactions.append(self.app_token)
        self.app_port = port()
        self.app_url = f"http://127.0.0.1:{self.app_port}"
        self.store = self.private / (broker + "-application-ledger")
        self.start_app()
        self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
        self.publisher, self.publisher_url = self.sidecar("qualification-publisher", self.app_port)
        for scenario in SCENARIOS:
            try:
                observation = self.scenario(scenario)
                readback = self.readback()
                self.reconcile(scenario, observation, readback)
                self.record(broker, scenario, observation, readback, self.diagnostics())
            except (RuntimeError, TimeoutError, OSError, ValueError, KeyError) as error:
                readback, diagnostic = None, None
                try:
                    readback = self.readback()
                    diagnostic = self.diagnostics()
                except (RuntimeError, OSError):
                    pass
                self.record(broker, scenario, {"blockedBy": self.redact(str(error)), "failureClass": "observed-scenario-failure"}, readback, diagnostic)
                self.recover()
        self.stop(self.consumer)
        self.stop(self.publisher)
        self.stop(self.app)

    def scenario(self, scenario):
        selected = candidate_evidence(self.profile)
        if scenario == "crash-redelivery":
            event_id, _ = self.publish(data={"crashOnce": True})
            self.wait(lambda: self.app.poll() is not None)
            code = self.app.returncode
            self.start_app()
            self.stop(self.consumer)
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            self.wait(lambda: self.count(event_id) == 1)
            return {"messageId": event_id, "receiptCount": self.count(event_id, "receipt"), "effectCount": self.count(event_id), "crashExitCode": code, "sameId": True}
        if scenario == "broker-restart":
            self.stop(self.consumer)
            event_id, status = self.publish()
            before = json.loads(self.docker("inspect", self.broker_container)[1])[0]["Id"]
            restart = self.restart_broker()
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            self.wait(lambda: self.count(event_id) == 1)
            after = json.loads(self.docker("inspect", self.broker_container)[1])[0]["Id"]
            return {"messageId": event_id, "beforeContainerId": before, "afterContainerId": after, "effectCount": self.count(event_id), "publishedWhileOffline": status < 300, "restartReceipt": restart}
        if scenario == "durable-quarantine":
            blocked = self.store / "quarantine-blocked"
            blocked.touch()
            event_id, _ = self.publish("poison")
            self.wait(lambda: any(row["id"] == event_id and row["route"] == "/quarantine" for row in self.readback()["ledger"]))
            self.stop(self.consumer)
            restart = self.restart_broker()
            blocked.unlink()
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            survived = False
            try:
                self.wait(lambda: self.count(event_id) == 1, timeout=10)
                survived = True
            except TimeoutError:
                pass
            return {"messageId": event_id, "poisonReceipts": sum(x["kind"] == "receipt" and x["id"] == event_id and x["route"] == "/poison" for x in self.readback()["ledger"]), "quarantineEffects": self.count(event_id), "survivedRestart": survived, "captureBlockedBeforeBrokerRestart": True, "restartReceipt": restart}
        if scenario == "failed-diversion":
            event_id, _ = self.publish("failed-diversion")
            self.wait(lambda: self.count(event_id, "receipt") >= 3)
            before = self.count(event_id, "receipt")
            self.stop(self.consumer)
            restart = self.restart_broker()
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            recovered = False
            try:
                self.wait(lambda: self.count(event_id, "receipt") > before, timeout=10)
                recovered = True
            except TimeoutError:
                pass
            logs = "\n".join(row[3].read_text() for row in self.processes if "--app-id" in row[1])
            denied = bool(re.search(r"(not allowed|denied|forbidden).*qualification[.]quarantine-denied|qualification[.]quarantine-denied.*(not allowed|denied|forbidden)", logs, re.I))
            return {"messageId": event_id, "denialObserved": denied, "quarantineEffects": self.count(event_id), "sourceRecoveredAfterRestart": recovered, "beforeRestartReceiptCount": before, "restartReceipt": restart}
        if scenario == "retention-expiry":
            if self.broker == "kafka":
                return self.kafka_retention()
            self.stop(self.consumer)
            expired, _ = self.publish("expiry", ttl=1)
            control, _ = self.publish("events")
            started = time.monotonic()
            time.sleep(3)
            diagnostic = self.diagnostics()
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            self.wait(lambda: self.count(control) == 1)
            return {"messageId": control, "expiredMessageId": expired, "controlEffects": self.count(control), "expiredEffects": self.count(expired), "outageSeconds": time.monotonic() - started, "brokerRetentionObserved": diagnostic["exitCode"] == 0 and self.broker == "rabbitmq", "limitation": "Kafka native log expiry/replay after acknowledgement remains unproven; this vector observes Dapr TTL only." if self.broker == "kafka" else "Bounded quorum-queue backlog/expiry observation only."}
        if scenario == "stable-id-deduplication":
            event_id, _ = self.publish()
            self.publish(event_id=event_id)
            self.wait(lambda: self.count(event_id, "receipt") >= 2)
            return {"messageId": event_id, "receiptCount": self.count(event_id, "receipt"), "effectCount": self.count(event_id), "sameId": True}
        if scenario == "app-topic-scopes":
            event_id, _ = self.publish()
            self.wait(lambda: self.count(event_id) == 1)
            forbidden, endpoint = self.sidecar("qualification-forbidden", self.app_port)
            try:
                forbidden_app_id, forbidden_app = self.publish(endpoint=endpoint)
                forbidden_topic_id, forbidden_topic = self.publish("not-enrolled")
                metadata = self.request(endpoint + "/v1.0/metadata")[1]
                return {"messageId": event_id, "allowedEffects": self.count(event_id), "forbiddenAppStatus": forbidden_app, "forbiddenTopicStatus": forbidden_topic, "forbiddenSubscriptions": len(metadata.get("subscriptions", [])), "forbiddenAppMessageId": forbidden_app_id, "forbiddenTopicMessageId": forbidden_topic_id}
            finally:
                self.stop(forbidden)
        if scenario in ("tls-negative", "missing-secret"):
            event_id, _ = self.publish()
            self.wait(lambda: self.count(event_id) == 1)
            negative, endpoint = self.sidecar("qualification-publisher", self.app_port, mutation=scenario, ready=False)
            try:
                exited = True
                try:
                    negative.wait(timeout=15)
                except subprocess.TimeoutExpired:
                    exited = False
                negative_ready = self.request(endpoint + "/v1.0/healthz")[0] == 204
                code = negative.returncode
                log = next(row[3] for row in self.processes if row[0] is negative).read_text()
                resource_dir = str(negative.args[negative.args.index("--resources-path") + 1])
                return {"messageId": event_id, "allowedEffects": self.count(event_id), "negativeReady": negative_ready, "negativeExitCode": code, "negativeExitedNaturally": exited, "negativeResourceDirectory": resource_dir, "diagnosticMatched": bool(re.search("certificate|failed to get secret|permission denied|not allowed", log, re.I))}
            finally:
                self.stop(negative)
        if scenario == "secret-rotation":
            if self.broker == "kafka" and profile_diagnostic_version(self.profile) in (2, 3):
                return self.kafka_secret_rotation_v2()
            # Publish new generation, restart both startup-loaded consumers,
            # then revoke the old broker credential and verify denial separately.
            old_publisher, old_endpoint = self.publisher, self.publisher_url
            if self.broker == "rabbitmq":
                self.password = secrets.token_urlsafe(24)
                self.redactions.append(self.password)
                self.docker("exec", self.broker_container, "rabbitmqctl", "add_user", "qualification-v2", self.password)
                exact_resources = self.profile["topics"] + ["qualification-consumer-" + topic for topic in self.profile["topics"]]
                grant = "^(" + "|".join(re.escape(name) for name in exact_resources) + ")$"
                self.docker("exec", self.broker_container, "rabbitmqctl", "set_permissions", "qualification-v2", grant, grant, grant)
                self.broker_secret["connectionString"] = f"amqps://qualification-v2:{self.password}@127.0.0.1:{self.broker_port}/%2F"
            else:
                for topic in self.profile["topics"]:
                    if topic != "qualification.missing-binding":
                        self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=rotated", "--operation", "Read", "--operation", "Write", "--operation", "Describe", "--topic", topic)
                self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=rotated", "--operation", "Read", "--group", "qualification-consumer")
                self.broker_secret.update({"clientCert": (self.private / "rotated.crt").read_text(), "clientKey": (self.private / "rotated.key").read_text()})
            self.bao("secret/data/dapr/qualification-" + self.broker, {"data": self.broker_secret})
            self.stop(self.consumer)
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            self.publisher, self.publisher_url = self.sidecar("qualification-publisher", self.app_port)
            event_id, new_status = self.publish()
            self.wait(lambda: self.count(event_id) == 1)
            revocations = []
            if self.broker == "rabbitmq":
                self.docker("exec", self.broker_container, "rabbitmqctl", "delete_user", "qualification")
                revocations.append(len(self.receipts) - 1)
            else:
                for topic in self.profile["topics"]:
                    if topic != "qualification.missing-binding":
                        self.kafka("kafka-acls.sh", "--add", "--deny-principal", "User:CN=client", "--operation", "All", "--topic", topic)
                        revocations.append(len(self.receipts) - 1)
            if selected:
                if self.broker == "rabbitmq":
                    self.docker("exec", self.broker_container, "rabbitmqctl", "list_users", "--formatter=json")
                else:
                    self.kafka("kafka-acls.sh", "--list", "--topic", "qualification.events")
                state_receipt = len(self.receipts) - 1
            stale_id, stale_status = self.publish(endpoint=old_endpoint)
            stale_receipt = len(self.receipts) - 1
            # Retain a bounded observation window for delayed effects. Even an
            # explicit denial never proves that every uncertain request is absent.
            if selected:
                deadline = time.monotonic() + 3
                while time.monotonic() < deadline and self.count(stale_id) == 0:
                    time.sleep(.2)
            denied = (attributable_denial(self.broker, self.receipts[stale_receipt]) if selected else 400 <= stale_status < 599) and self.count(stale_id) == 0
            self.stop(old_publisher)
            observation = {"messageId": event_id, "oldGenerationDenied": denied, "newGenerationEffects": self.count(event_id), "controlledRestart": True, "staleMessageId": stale_id, "stalePublishStatus": stale_status}
            if selected:
                observation.update(diagnosticVersion=1, newPublishStatus=new_status,
                    denialObservation={"publicationReceipt": stale_receipt, "revocationReceipts": revocations, "stateReceipt": state_receipt})
            return observation
        if scenario == "cancellation-backpressure":
            if self.broker == "kafka" and profile_diagnostic_version(self.profile) in (2, 3):
                return self.kafka_pressure_v2()
            self.stop(self.consumer)
            quota_receipt = None
            policy = None
            states = {}
            if selected:
                if self.broker == "rabbitmq":
                    _, output = self.docker("exec", self.broker_container, "rabbitmqctl", "list_queues", "name", "policy", "effective_policy_definition", "--formatter=json")
                    policy = {"policyReceipt": self.pressure_policy_receipt, "queueReceipt": len(self.receipts) - 1}
                    if not rabbitmq_pressure_effective(output):
                        raise RuntimeError("RabbitMQ backpressure policy is not effective on the exact consumer queue")
                else:
                    states["before"] = self.pressure_state()
            if self.broker == "kafka":
                self.kafka("kafka-configs.sh", "--alter", "--entity-type", "clients", "--entity-name", "qualification", "--add-config", "producer_byte_rate=1024")
                quota_receipt = len(self.receipts) - 1
            try:
                results = [self.publish("backpressure", data={"padding": "x" * 8192} if self.broker == "kafka" else None,
                                        timeout=12 if self.broker == "kafka" else 5) for _ in range(8)]
            finally:
                if self.broker == "kafka":
                    self.kafka("kafka-configs.sh", "--alter", "--entity-type", "clients", "--entity-name", "qualification", "--delete-config", "producer_byte_rate")
            if selected and self.broker == "kafka":
                states["afterPublish"] = self.pressure_state()
            self.docker("pause", self.broker_container)
            started = time.monotonic()
            try:
                cancelled_id, status = self.publish(timeout=1)
                bounded = time.monotonic() - started
            finally:
                self.docker("unpause", self.broker_container)
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            deadline = time.monotonic() + 10
            while time.monotonic() < deadline and any(code < 300 and self.count(event_id) == 0 for event_id, code in results):
                time.sleep(0.2)
            loss = sum(code < 300 and self.count(event_id) == 0 for event_id, code in results)
            observation = {"cancelled": status == 599, "cancelledMessageId": cancelled_id, "cancelledEffects": self.count(cancelled_id), "boundedSeconds": bounded, "negativeConfirmRejected": any(400 <= code < 599 for _, code in results), "acknowledgedLoss": loss, "publishResults": [{"id": event_id, "status": code} for event_id, code in results], "quotaReceipt": quota_receipt}
            if selected:
                if self.broker == "kafka":
                    states["afterReadback"] = self.pressure_state()
                observation.update(diagnosticVersion=1, policyObservation=policy, brokerStateReceipts=states,
                    consumerGroupStates={phase: kafka_group_available(self.receipts[indexes[2]]) for phase, indexes in states.items()})
            return observation
        if scenario == "missing-bindings":
            event_id, _ = self.publish()
            self.wait(lambda: self.count(event_id) == 1)
            if selected:
                before_receipt, absent_before = self.binding_inventory()
            missing_id, status = self.publish("missing-binding")
            observation = {"messageId": event_id, "unboundPublishStatus": status, "allowedEffects": self.count(event_id), "bindingAbsent": True, "unboundMessageId": missing_id}
            if selected:
                after_receipt, absent_after = self.binding_inventory()
                observation.update(diagnosticVersion=profile_diagnostic_version(self.profile), bindingAbsent=absent_before and absent_after,
                    bindingObservation={"beforeReceipt": before_receipt, "afterReceipt": after_receipt})
            return observation
        raise ValueError(scenario)

    def kafka_secret_rotation_v2(self):
        """B1-lean: dedicated live old_publisher, < 2.5s pre-rotation control, and untruncated DENY audit."""
        version = profile_diagnostic_version(self.profile)
        audit_pattern = kafka_b1_deny_audit_pattern(version)
        self.stop(self.publisher)
        old_publisher, old_endpoint = self.sidecar("qualification-publisher", self.app_port)
        old_port = int(old_endpoint.rsplit(":", 1)[1])
        old_pid = old_publisher.pid
        old_cert_sha = hashlib.sha256((self.private / "client.crt").read_bytes()).hexdigest()
        old_kv_version = getattr(self, "broker_secret_version", None)
        try:
            pre_liveness_receipt, alive_pre_rotation = self.record_liveness(old_publisher, old_port, "pre-rotation")
            pre_id, pre_status = self.publish(endpoint=old_endpoint, timeout=5)
            pre_receipt = len(self.receipts) - 1
            pre_elapsed = self.receipts[pre_receipt]["elapsedSeconds"]
            if pre_status == 204:
                self.wait(lambda: self.count(pre_id) == 1)
            for topic in self.profile["topics"]:
                if topic != "qualification.missing-binding":
                    self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=rotated", "--operation", "Read", "--operation", "Write", "--operation", "Describe", "--topic", topic)
            self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=rotated", "--operation", "Read", "--group", "qualification-consumer")
            self.broker_secret.update({"clientCert": (self.private / "rotated.crt").read_text(), "clientKey": (self.private / "rotated.key").read_text()})
            rotated_response = self.bao("secret/data/dapr/qualification-kafka", {"data": self.broker_secret})
            new_kv_version = (rotated_response.get("data") or {}).get("version") if isinstance(rotated_response, dict) else None
            self.receipts.append({
                "argv": ["OPENBAO", "kv-version", "qualification-kafka", "rotated"],
                "startedUtc": utc(),
                "endedUtc": utc(),
                "exitCode": 0,
                "output": json.dumps({"newVersion": new_kv_version, "oldVersion": old_kv_version}, sort_keys=True),
            })
            kv_version_receipt = len(self.receipts) - 1
            self.broker_secret_version = new_kv_version
            new_cert_sha = hashlib.sha256((self.private / "rotated.crt").read_bytes()).hexdigest()
            self.stop(self.consumer)
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            self.publisher, self.publisher_url = self.sidecar("qualification-publisher", self.app_port)
            new_port = int(self.publisher_url.rsplit(":", 1)[1])
            new_pid = self.publisher.pid
            event_id, new_status = self.publish()
            new_receipt = len(self.receipts) - 1
            if new_status == 204:
                self.wait(lambda: self.count(event_id) == 1)
            revocations = []
            for topic in self.profile["topics"]:
                if topic != "qualification.missing-binding":
                    self.kafka("kafka-acls.sh", "--add", "--deny-principal", "User:CN=client", "--operation", "All", "--topic", topic)
                    revocations.append(len(self.receipts) - 1)
            self.kafka("kafka-acls.sh", "--list", "--topic", "qualification.events")
            state_receipt = len(self.receipts) - 1
            audit_source, before_audit_receipt, before_audit_text = self.capture_kafka_authorizer_log()
            pre_stale_liveness_receipt, alive_pre_stale = self.record_liveness(old_publisher, old_port, "pre-stale")
            stale_id, stale_status = self.publish(endpoint=old_endpoint, timeout=5)
            stale_receipt = len(self.receipts) - 1
            post_stale_liveness_receipt, alive_post_stale = self.record_liveness(old_publisher, old_port, "post-stale")
            audit_deadline = time.monotonic() + 1.0
            while True:
                audit_source_after, after_audit_receipt, after_audit_text = self.capture_kafka_authorizer_log(source_hint=audit_source)
                if not after_audit_text.startswith(before_audit_text):
                    raise RuntimeError("broker authorizer log was truncated or rewritten between pre-stale and post-stale captures")
                delta_text = after_audit_text[len(before_audit_text):]
                audit_deny_matched = bool(audit_pattern.search(delta_text))
                if audit_deny_matched or time.monotonic() >= audit_deadline:
                    break
                time.sleep(0.2)
            audit_path = "kafka/secret-rotation/authorizer-audit-delta.log"
            retained_audit = self.output / audit_path
            retained_audit.parent.mkdir(parents=True, exist_ok=True)
            retained_audit.write_text(delta_text, encoding="utf-8")
            deadline = time.monotonic() + 3
            while time.monotonic() < deadline and self.count(stale_id) == 0:
                time.sleep(0.2)
            stale_elapsed = self.receipts[stale_receipt].get("elapsedSeconds", 999)
            stale_receipts = self.count(stale_id, "receipt")
            stale_effects = self.count(stale_id)
            denied = (
                attributable_denial(self.broker, self.receipts[stale_receipt])
                and stale_elapsed <= 5
                and audit_deny_matched
                and stale_receipts == 0
                and stale_effects == 0
            )
            return {
                "diagnosticVersion": version,
                "messageId": event_id,
                "preRotationMessageId": pre_id,
                "preRotationPublishStatus": pre_status,
                "preRotationElapsedSeconds": pre_elapsed,
                "preRotationEffects": self.count(pre_id),
                "preRotationReceiptCount": self.count(pre_id, "receipt"),
                "newPublishStatus": new_status,
                "newGenerationEffects": self.count(event_id),
                "staleMessageId": stale_id,
                "stalePublishStatus": stale_status,
                "staleReceiptCount": stale_receipts,
                "staleEffects": stale_effects,
                "oldGenerationDenied": denied,
                "brokerAuditDenyMatched": audit_deny_matched,
                "controlledRestart": True,
                "rotationIsolation": {
                    "oldPublisherPid": old_pid,
                    "newPublisherPid": new_pid,
                    "oldPublisherHttpPort": old_port,
                    "newPublisherHttpPort": new_port,
                    "oldCertSha256": old_cert_sha,
                    "newCertSha256": new_cert_sha,
                    "oldKvVersion": old_kv_version,
                    "newKvVersion": new_kv_version,
                    "kvVersionReceipt": kv_version_receipt,
                    "livenessReceipts": {
                        "preRotation": pre_liveness_receipt,
                        "preStale": pre_stale_liveness_receipt,
                        "postStale": post_stale_liveness_receipt,
                    },
                    "oldPublisherAlivePreRotation": alive_pre_rotation,
                    "oldPublisherAlivePreStale": alive_pre_stale,
                    "oldPublisherAlivePostStale": alive_post_stale,
                    "coldCertRevocationClaimed": False,
                    "wireCloudEventCorrelationClaimed": False,
                },
                "denialObservation": {
                    "preRotationPublicationReceipt": pre_receipt,
                    "newPublicationReceipt": new_receipt,
                    "publicationReceipt": stale_receipt,
                    "revocationReceipts": revocations,
                    "stateReceipt": state_receipt,
                    "auditLog": {
                        "source": audit_source_after,
                        "beforeReceipt": before_audit_receipt,
                        "afterReceipt": after_audit_receipt,
                        "beforeSha256": hashlib.sha256(before_audit_text.encode("utf-8")).hexdigest(),
                        "afterSha256": hashlib.sha256(after_audit_text.encode("utf-8")).hexdigest(),
                        "deltaPath": audit_path,
                        "deltaSha256": digest(retained_audit),
                        "truncated": False,
                    },
                },
            }
        finally:
            self.stop(old_publisher)

    def kafka_pressure_v2(self):
        """A1: dynamic min.insync.replicas=2 quorum rejection, recovery controls, and paused-broker cancel."""
        version = profile_diagnostic_version(self.profile)
        self.stop(self.consumer)
        if version == 3:
            code, output = self.kafka("kafka-topics.sh", "--describe", "--topic", "qualification.backpressure", check=False)
            if not (code == 0 and kafka_isr_recovered(output)):
                self.kafka("kafka-leader-election.sh", "--election-type", "PREFERRED",
                           "--topic", "qualification.backpressure", "--partition", "0", check=False)

                def preferred_leader_ready():
                    desc_code, desc_out = self.kafka("kafka-topics.sh", "--describe", "--topic", "qualification.backpressure", check=False)
                    return desc_code == 0 and kafka_isr_recovered(desc_out)

                self.wait(preferred_leader_ready, timeout=30)
        pre_results = [self.publish("backpressure", timeout=12) for _ in range(2)]
        states = {"before": self.pressure_state()}
        self.kafka("kafka-configs.sh", "--alter", "--entity-type", "topics", "--entity-name", "qualification.backpressure", "--add-config", "min.insync.replicas=2")
        apply_receipt = len(self.receipts) - 1
        follower_stop_receipt = None
        describe_isr_degraded_receipt = None
        follower_start_receipt = None
        describe_isr_recovered_receipt = None
        follower_stopped = False
        body_succeeded = False
        try:
            self.kafka("kafka-configs.sh", "--describe", "--entity-type", "topics", "--entity-name", "qualification.backpressure", "--all")
            describe_effective_receipt = len(self.receipts) - 1
            if version == 3:
                follower_stopped = True
                self.docker("stop", self.kafka_follower_container, timeout=60)
                follower_stop_receipt = len(self.receipts) - 1

                def isr_shrunk():
                    code, output = self.kafka("kafka-topics.sh", "--describe", "--topic", "qualification.backpressure", check=False)
                    if code == 0 and kafka_isr_degraded(output):
                        return len(self.receipts) - 1
                    return None

                describe_isr_degraded_receipt = self.wait(isr_shrunk, timeout=30)
            fault_results = [self.publish("backpressure", timeout=12) for _ in range(3)]
            body_succeeded = True
        finally:
            try:
                if version == 3 and follower_stopped:
                    self.docker("start", self.kafka_follower_container, timeout=60)
                    follower_start_receipt = len(self.receipts) - 1
                    if getattr(self, "broker2_port", None):
                        self.refresh_forwarder("kafka-2", self.kafka_follower_container, self.broker2_port)
            finally:
                self.kafka("kafka-configs.sh", "--alter", "--entity-type", "topics", "--entity-name", "qualification.backpressure", "--delete-config", "min.insync.replicas")
                remove_receipt = len(self.receipts) - 1
                self.kafka("kafka-configs.sh", "--describe", "--entity-type", "topics", "--entity-name", "qualification.backpressure", "--all")
                describe_restored_receipt = len(self.receipts) - 1
            if version == 3 and follower_stopped:
                def isr_restored():
                    code, output = self.kafka("kafka-topics.sh", "--describe", "--topic", "qualification.backpressure", check=False)
                    if code == 0 and kafka_isr_recovered(output):
                        return len(self.receipts) - 1
                    return None

                try:
                    describe_isr_recovered_receipt = self.wait(isr_restored, timeout=45)
                except TimeoutError:
                    if body_succeeded:
                        raise
        post_results = [self.publish("backpressure", timeout=12) for _ in range(2)]
        results = [*pre_results, *fault_results, *post_results]
        states["afterPublish"] = self.pressure_state()
        self.docker("pause", self.broker_container)
        started = time.monotonic()
        try:
            cancelled_id, status = self.publish(timeout=1)
            bounded = time.monotonic() - started
        finally:
            self.docker("unpause", self.broker_container)
        self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
        deadline = time.monotonic() + 10
        while time.monotonic() < deadline and any(code < 300 and self.count(event_id) == 0 for event_id, code in results):
            time.sleep(0.2)
        states["afterReadback"] = self.pressure_state()
        pre_rows = [{"id": event_id, "status": code} for event_id, code in pre_results]
        fault_rows = [{"id": event_id, "status": code} for event_id, code in fault_results]
        post_rows = [{"id": event_id, "status": code} for event_id, code in post_results]
        all_rows = [*pre_rows, *fault_rows, *post_rows]
        loss = sum(row["status"] < 300 and self.count(row["id"]) == 0 for row in all_rows)
        rejected_persisted = sum(row["status"] >= 300 and self.count(row["id"]) > 0 for row in all_rows)
        fault_observation = {
            "applyReceipt": apply_receipt,
            "describeEffectiveReceipt": describe_effective_receipt,
            "removeReceipt": remove_receipt,
            "describeRestoredReceipt": describe_restored_receipt,
        }
        if version == 3:
            fault_observation.update({
                "followerStopReceipt": follower_stop_receipt,
                "describeIsrDegradedReceipt": describe_isr_degraded_receipt,
                "followerStartReceipt": follower_start_receipt,
                "describeIsrRecoveredReceipt": describe_isr_recovered_receipt,
            })
        return {
            "diagnosticVersion": version,
            "cancelled": status == 599,
            "cancelledMessageId": cancelled_id,
            "cancelledEffects": self.count(cancelled_id),
            "boundedSeconds": bounded,
            "negativeConfirmRejected": False,
            "acknowledgedBeforeCount": sum(row["status"] == 204 for row in pre_rows),
            "acknowledgedAfterCount": sum(row["status"] == 204 for row in post_rows),
            "acknowledgedCount": sum(row["status"] < 300 for row in all_rows),
            "acknowledgedLoss": loss,
            "rejectedPersistedEffects": rejected_persisted,
            "publishResults": all_rows,
            "preFaultResults": pre_rows,
            "faultResults": fault_rows,
            "postFaultResults": post_rows,
            "pressureFaultObservation": fault_observation,
            "brokerStateReceipts": states,
            "consumerGroupStates": {
                phase: kafka_group_available(self.receipts[indexes[2]]) for phase, indexes in states.items()
            },
        }

    def kafka_retention(self):
        """Observe native retained-log expiry and acknowledged replay through Dapr."""
        self.kafka("kafka-configs.sh", "--alter", "--entity-type", "topics", "--entity-name", "qualification.expiry",
                   "--add-config", "retention.ms=3000,segment.ms=1000,segment.bytes=1048576,file.delete.delay.ms=1000")
        self.stop(self.consumer)
        expired, _ = self.publish("expiry", ttl=1, data={"padding": "x" * 700000})
        # Multiple large records roll closed segments; Kafka does not delete
        # its current active segment solely because retention time elapsed.
        for _ in range(4):
            self.publish("expiry", ttl=1, data={"padding": "x" * 700000})
        control, _ = self.publish("events")
        started = time.monotonic()
        offset_receipts = []

        def earliest_advanced():
            code, output = self.kafka("kafka-get-offsets.sh", "--topic", "qualification.expiry", "--time", "earliest", check=False)
            offset_receipts.append(len(self.receipts) - 1)
            return code == 0 and any(line.startswith("qualification.expiry:0:") and int(line.rsplit(":", 1)[1]) > 0 for line in output.splitlines())

        expired_natively = False
        try:
            self.wait(earliest_advanced, timeout=25)
            expired_natively = True
        except TimeoutError:
            pass
        self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
        self.wait(lambda: self.count(control) == 1)
        receipts_before = self.count(control, "receipt")
        self.stop(self.consumer)
        self.kafka_group = "qualification-replay"
        self.kafka("kafka-acls.sh", "--add", "--allow-principal", "User:CN=client", "--operation", "Read", "--group", self.kafka_group)
        replay = False
        try:
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
            self.wait(lambda: self.count(control, "receipt") > receipts_before, timeout=15)
            replay = True
        except TimeoutError:
            pass
        finally:
            self.stop(self.consumer)
            self.kafka_group = None
            self.consumer, self.consumer_url = self.sidecar("qualification-consumer", self.app_port)
        return {"messageId": control, "expiredMessageId": expired, "controlEffects": self.count(control),
                "expiredEffects": self.count(expired), "outageSeconds": time.monotonic() - started,
                "brokerRetentionObserved": expired_natively and replay, "nativeExpiryObserved": expired_natively,
                "acknowledgedReplayObserved": replay, "beforeReplayReceiptCount": receipts_before,
                "offsetReceipts": offset_receipts}

    def finish(self):
        # Cleanup continues across independent failures and always seals its outcome.
        signal.signal(signal.SIGTERM, signal.SIG_IGN)
        signal.signal(signal.SIGINT, signal.SIG_IGN)
        for process, argv, started, log in self.processes:
            try:
                self.stop(process)
                self.receipts.append({"argv": [str(x) for x in argv], "startedUtc": started, "endedUtc": utc(), "exitCode": process.returncode, "output": self.redact(log.read_text())})
            except Exception as error:
                self.cleanup_errors.append(str(error))
        remaining, after = [], {}
        if self.context is not None:
            custody_valid = True
            unresolved = set()
            for cidfile in reversed(self.containers):
                if not cidfile.exists():
                    continue
                identity = cidfile.read_text().strip()
                unresolved.add(identity)
                if not custody_valid:
                    continue
                try:
                    if not re.fullmatch(r"[a-f0-9]{64}", identity):
                        raise ValueError("invalid owned container ID")
                    code, output = self.docker("inspect", identity, check=False)
                    if code == 0:
                        owned = json.loads(output)[0]
                        if owned["Id"] != identity or owned["Config"].get("Labels", {}).get("hexalith.qualification") != self.run_id:
                            raise ValueError("refusing cleanup of unowned container ID")
                        if profile_diagnostic_version(self.profile) in (2, 3):
                            self.docker("logs", identity, check=False)
                        else:
                            self.docker("logs", "--tail", "150", identity, check=False)
                        self.docker("unpause", identity, check=False)
                        self.docker("rm", "-f", "-v", identity)
                    # A failed inspect is not proof of absence. Inventory independently.
                    code, present = self.docker("ps", "-aq", "--no-trunc")
                    if code == 0 and identity not in present.split():
                        unresolved.discard(identity)
                except Exception as error:
                    self.cleanup_errors.append(identity + ": " + str(error))
                    if isinstance(error, CustodyError):
                        custody_valid = False
            for net_id in reversed(getattr(self, "networks", [])):
                if not net_id:
                    continue
                unresolved.add(net_id)
                if not custody_valid:
                    continue
                try:
                    code, output = self.docker("network", "inspect", net_id, check=False)
                    if code == 0:
                        owned = json.loads(output)[0]
                        if (owned.get("Labels") or {}).get("hexalith.qualification") != self.run_id:
                            raise ValueError("refusing cleanup of unowned network ID")
                        actual_net_id = owned["Id"]
                        self.docker("network", "rm", actual_net_id)
                        net_check_id = actual_net_id
                    else:
                        net_check_id = net_id
                    if re.fullmatch(r"[a-f0-9]{64}", net_check_id):
                        code, present = self.docker("network", "ls", "-q", "--no-trunc")
                    else:
                        code, present = self.docker("network", "ls", "--format", "{{.Name}}")
                    if code == 0 and net_check_id not in present.split():
                        unresolved.discard(net_id)
                except Exception as error:
                    self.cleanup_errors.append(net_id + ": " + str(error))
                    if isinstance(error, CustodyError):
                        custody_valid = False
            if custody_valid:
                try:
                    # Cleanup the private mounted tree only after independent ID cleanup.
                    if self.containers and not unresolved:
                        helper = self.container("private-cleanup", image_reference(self.profile, "openbao"),
                            ["-ec", f"chown -R {os.getuid()}:{os.getgid()} /cleanup\nchmod -R u+rwX /cleanup"],
                            ["--network", "none", "--user", "0", "-v", f"{self.private_parent}:/cleanup", "--entrypoint", "/bin/sh"])
                        unresolved.add(helper)
                        self.docker("wait", helper)
                        self.docker("rm", "-v", helper)
                        unresolved.discard(helper)
                    _, output = self.docker("ps", "-aq", "--no-trunc", "--filter", "label=hexalith.qualification=" + self.run_id)
                    unresolved.update(output.split())
                    _, net_present = self.docker("network", "ls", "-q", "--no-trunc", "--filter", "label=hexalith.qualification=" + self.run_id)
                    unresolved.update(net_present.split())
                except Exception as error:
                    self.cleanup_errors.append(str(error))
                    for cidfile in self.containers:
                        if cidfile.exists(): unresolved.add(cidfile.read_text().strip())
            remaining = sorted(unresolved)
            try:
                after = self.inventory()
            except Exception as error:
                self.cleanup_errors.append("baseline comparison unavailable: " + str(error))
        remaining = sorted(set(remaining + getattr(self, "child_remaining", [])))
        journal = getattr(self, 'resource_journal', None)
        if journal is not None:
            try:
                reconciled = cleanup_child_resources(self, journal)
                remaining += [row.get('id') or row['name'] for row in reconciled['resources'] if not row['absent']]
                if not reconciled['complete']: self.cleanup_errors.append('owned resource journal reconciliation incomplete')
            except Exception as failure:
                self.cleanup_errors.append('owned resource journal reconciliation: ' + str(failure))
                remaining.append('unresolved-owner-journal')
        if not remaining:
            try:
                shutil.rmtree(self.private_parent)
            except OSError as error:
                self.cleanup_errors.append("private cleanup: " + str(error))
        self.cleanup_complete = not self.cleanup_errors and not remaining and all(after.get(key) == value for key, value in self.before.items())
        self.finalize_receipts(remaining, after)
        if self.docker_owner is not None:
            self.docker_owner.close()

    def finalize_receipts(self, remaining, after):
        write_json(self.output / "workspace-after.json", after)
        if not (self.output / "workspace-before.json").exists():
            write_json(self.output / "workspace-before.json", self.before)
        write_json(self.output / "cleanup.json", {"ownedResourcesRemaining": remaining, "complete": self.cleanup_complete, "errors": self.cleanup_errors, "unrelatedContainersUnchanged": all(after.get(key) == value for key, value in self.before.items()), "ownershipLabel": self.run_id, "privateMaterialRemoved": not self.private_parent.exists()})
        write_json(self.output / "execution-identities.json", self.identities)
        write_json(self.output / "commands.json", self.receipts)
        if getattr(self, "platform_configuration", None) is not None:
            write_json(self.output / RENDERED_PATH, self.rendered_inputs)
        if getattr(self, "regression", False):
            return
        self.packet["artifacts"] = {str(p.relative_to(self.output)): digest(p) for p in sorted(self.output.rglob("*")) if p.is_file()}
        write_json(self.output / "packet.json", self.packet)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profile", type=Path, required=True)
    parser.add_argument("--platform-config", type=Path, help="bounded schema-1 Platform JSON paired with an explicit Platform profile")
    parser.add_argument("--exclusive-worker", type=Path, default=os.environ.get("QUALIFICATION_EXCLUSIVE_WORKER"), help="exclusive disposable worker allocation JSON; required before Docker mutation")
    parser.add_argument("--brokers", default=None)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--validate-only", action="store_true", help="check profile and configuration offline without creating a packet")
    args = parser.parse_args()
    signal.signal(signal.SIGTERM, lambda *_: (_ for _ in ()).throw(KeyboardInterrupt()))
    if not args.validate_only and args.output is None:
        parser.error("--output is required for capture")
    try:
        if args.validate_only:
            profile_bytes, profile, configuration_bytes, config = Run.input_selection(args)
            allowed = profile_brokers(profile)
            receipt = {"profile": profile_path(profile), "profileSha256": hashlib.sha256(profile_bytes).hexdigest(),
                       "brokers": list(allowed), "diagnosticVersion": profile_diagnostic_version(profile),
                       "lockedInputs": len(profile["inputs"]), "vectors": len(allowed) * len(SCENARIOS)}
            if config is not None:
                receipt["configuration"] = provenance(configuration_bytes, config, allowed_brokers=allowed)
                receipt["componentSha256"] = {}
                for broker in allowed:
                    path = ROOT / "deploy/dapr/qualification" / (broker + ".yaml")
                    rendered = component_source(path.read_text(), broker, config)
                    receipt["componentSha256"][broker] = hashlib.sha256(rendered.encode()).hexdigest()
            if profile.get("captureAdmission") == "blocked":
                receipt["captureAdmission"] = "blocked"
            print(json.dumps(receipt, indent=2))
            return 0
        run = Run(args)
    except (ValueError, KeyError, TypeError, OSError) as error:
        print(f"FAIL: qualification input rejected: {error}")
        return 1
    blocker = None
    allowed = profile_brokers(run.profile)
    try:
        run.prepare()
        for broker in allowed:
            try:
                run.run_broker(broker)
            except (RuntimeError, TimeoutError, OSError, ValueError, KeyError) as error:
                blocker = str(error)
                for scenario in SCENARIOS:
                    if scenario not in run.packet["brokers"].get(broker, {}):
                        run.record(broker, scenario, {"blockedBy": run.redact(blocker), "failureClass": "infrastructure-blocker"})
    except (RuntimeError, TimeoutError, OSError, ValueError, KeyError, KeyboardInterrupt) as error:
        blocker = str(error)
    finally:
        for broker in allowed:
            for scenario in SCENARIOS:
                if scenario not in run.packet["brokers"].get(broker, {}):
                    run.record(broker, scenario, {"blockedBy": run.redact(blocker or "not executed"), "failureClass": "infrastructure-blocker"})
        run.finish()
    failures = [f"{b}/{s}" for b, outcomes in run.packet["brokers"].items() for s, row in outcomes.items() if row["result"] != "PASS"]
    print(json.dumps({"packet": str(run.output), "technicalQualification": "FAIL" if failures else "PASS", "failedScenarios": failures, "productionEligibility": "FAIL", "selectedBroker": None}, indent=2))
    return 1 if failures or not run.cleanup_complete else 0


if __name__ == "__main__":
    raise SystemExit(main())
