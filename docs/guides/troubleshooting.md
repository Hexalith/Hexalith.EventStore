[<- Back to Hexalith.EventStore](../../README.md)

# Troubleshooting Guide

This page covers common errors you may encounter during quickstart setup, DAPR integration, and deployment of Hexalith.EventStore. Issues are organized by symptom so you can quickly find the problem you are experiencing and follow step-by-step resolution instructions.

> **Prerequisites:** [Prerequisites and Local Dev Environment](../getting-started/prerequisites.md), [Quickstart Guide](../getting-started/quickstart.md)
>
> **See also:** [API Error Reference](../reference/problems/index.md) -- for HTTP error responses (400, 401, 403, 404, 409, 429, 500, 501, 503) returned by the Command and Query APIs.

## Quickstart Errors

These issues typically occur when setting up the project for the first time or running the sample application locally.

### Docker Daemon Not Running

**Symptom:** You see connection refused errors when starting the Aspire AppHost or running Docker commands:

```text
Cannot connect to the Docker daemon at unix:///var/run/docker.sock. Is the docker daemon running?
```

**Probable Cause:** Docker Desktop is not started, or the Docker service is not running. On Windows with WSL2, the WSL2 backend may need a restart.

**Resolution:**

1. Check if Docker is running:

    ```bash
    $ docker info
    ```

2. If Docker is not running, start Docker Desktop or the Docker service:

    ```bash
    # Linux
    $ sudo systemctl start docker

    # Windows (PowerShell, admin)
    $ Start-Service docker
    ```

3. If using WSL2 on Windows and Docker Desktop shows errors, restart the WSL2 backend:

    ```bash
    $ wsl --shutdown
    ```

    Then reopen Docker Desktop and wait for it to fully initialize.

4. Verify Docker is operational:

    ```bash
    $ docker run --rm hello-world
    ```

### Port Conflicts

**Symptom:** The application fails to start with an "address already in use" error:

```text
System.IO.IOException: Failed to bind to address http://localhost:8080: address already in use.
```

**Probable Cause:** Another process is using an application or infrastructure port. The Aspire AppHost allocates ports for the Command API (8080), the Keycloak-backed `security` resource, Redis (6379), and PostgreSQL (5432). The non-persistent `security` resource prefers `8180` (HTTP) and `8543` (management) and moves forward to the next free port when one is busy.

**Resolution:**

1. Identify which process is using the port:

    ```bash
    # Linux / macOS
    $ lsof -i :8080

    # Windows (PowerShell)
    $ netstat -ano | findstr :8080
    ```

2. Stop the conflicting process. Port `8080` belongs to the Command API and is not relocatable through configuration; free it or stop the other process. In the default mode a `security` port conflict usually resolves itself — the AppHost probes `8180`/`8543` at build time and walks forward to the next free port. That probe is a loopback bind that is released again before the container starts, so a port claimed in between (or held only on a non-loopback interface) can still leave the `security` container wedged in `Created`; free the port and restart if that happens.

3. Restart the AppHost after freeing the port. Persistent Keycloak reuse is rejected because realm identities and passwords are generated for every run.

### DAPR Sidecar Timeout

**Symptom:** The application starts but commands fail with HTTP 500 errors. Logs show DAPR sidecar connection failures:

```text
Dapr sidecar is not responding on http://localhost:3500
```

**Probable Cause:** DAPR (Distributed Application Runtime — a portable runtime for building microservices) is not initialized, or its component files are not loaded. DAPR runs as a sidecar process (a small helper application running alongside your main app) that handles state storage, messaging, and other infrastructure concerns.

**Resolution:**

1. Verify DAPR is installed:

    ```bash
    $ dapr --version
    ```

2. If DAPR is not installed, follow the [DAPR installation guide](https://docs.dapr.io/getting-started/install-dapr-cli/).

3. Initialize DAPR for local development. Use slim mode for unit/integration tests, or full mode for end-to-end tests:

    ```bash
    # Slim mode (no Docker containers, for Tier 2 tests)
    $ dapr init --slim

    # Full mode (with Redis and Zipkin containers, for Tier 3 tests)
    $ dapr init
    ```

4. Verify DAPR components are loaded:

    ```bash
    $ ls ~/.dapr/components/
    ```

5. Check DAPR sidecar logs for component loading errors:

    ```bash
    $ dapr logs --app-id eventstore
    ```

### .NET SDK Version Mismatch

**Symptom:** Build errors or unexpected runtime failures. Common error messages include:

```text
The current .NET SDK does not support targeting .NET 11.0. Either target .NET 10.0, or use a version of the .NET SDK that supports .NET 11.0.
```

**Probable Cause:** The project requires .NET 11 SDK version 11.0.100 as specified in `global.json`. An older or incompatible SDK version is installed. Current applications and tests require the .NET 11 ASP.NET Core runtime.

**Resolution:**

1. Check your installed SDK versions:

    ```bash
    $ dotnet --list-sdks
    ```

2. Verify the required version in `global.json`:

    ```json
    {
      "sdk": {
        "version": "11.0.100",
        "rollForward": "latestPatch"
      }
    }
    ```

3. If the required SDK is not installed, download it from the [.NET download page](https://dotnet.microsoft.com/download/dotnet/11.0).

4. Install the [.NET 11 ASP.NET Core runtime](https://dotnet.microsoft.com/download/dotnet/11.0) for applications and tests. Verify that both `Microsoft.NETCore.App 11.x` and `Microsoft.AspNetCore.App 11.x` appear:

    ```bash
    $ dotnet --list-runtimes
    ```

5. Verify the correct SDK is active:

    ```bash
    $ dotnet --version
    # Expected: 11.0.100 or later patch in the same feature band
    ```

### Sample Build Failure

**Symptom:** Restore or build errors when compiling the solution:

```text
error NU1101: Unable to find package Hexalith.EventStore.Contracts.
```

**Probable Cause:** NuGet packages have not been restored, the local package cache is stale, or the shared versions imported from `references/Hexalith.Builds/Props/Directory.Packages.props` are outdated.

**Resolution:**

1. Restore all NuGet packages using the solution file:

    ```bash
    $ dotnet restore Hexalith.EventStore.slnx
    ```

2. If restore fails, clear the local NuGet cache and retry:

    ```bash
    $ dotnet nuget locals all --clear
    $ dotnet restore Hexalith.EventStore.slnx
    ```

3. Build in Release configuration to verify everything compiles:

    ```bash
    $ dotnet build Hexalith.EventStore.slnx --configuration Release
    ```

4. If specific package versions are not found, check `references/Hexalith.Builds/Props/Directory.Packages.props`, the shared catalog imported by the root `Directory.Packages.props` wrapper.

## DAPR Integration Issues

These issues occur when the application is running but DAPR sidecar communication or component configuration is incorrect. DAPR uses a sidecar architecture where each application instance has a companion DAPR process that handles infrastructure concerns like state management, publish/subscribe messaging, and service invocation.

### Sidecar Injection Failure

**Symptom:** The DAPR sidecar does not start alongside your application. You see only `1/1` ready containers in Kubernetes instead of `2/2`, or no DAPR logs appear in local development.

**Probable Cause:** DAPR is not installed, the Aspire AppHost is not configured to add DAPR sidecars, or in Kubernetes the DAPR operator is not injecting sidecars.

**Resolution:**

1. Verify DAPR CLI is installed and initialized:

    ```bash
    $ dapr --version
    $ dapr status
    ```

2. In local development with Aspire, verify the AppHost configures DAPR sidecars. Check `src/Hexalith.EventStore.AppHost/Program.cs` for `.WithDaprSidecar()` calls.

3. In Kubernetes, verify DAPR annotations are present on your pod spec:

    ```yaml
    annotations:
      dapr.io/enabled: "true"
      dapr.io/app-id: "eventstore"
      dapr.io/app-port: "8080"
    ```

4. Verify the DAPR operator is running on the cluster:

    ```bash
    $ dapr status -k
    ```

5. Check DAPR sidecar logs for initialization errors:

    ```bash
    # Kubernetes
    $ kubectl logs <pod-name> -c daprd
    ```

### State Store Connection Timeout

**Symptom:** State store operations (reading/writing aggregate state, snapshots) time out or return errors:

```text
error connecting to state store: dial tcp 127.0.0.1:6379: connect: connection refused
```

**Probable Cause:** The state store backend (Redis, PostgreSQL, or CosmosDB) is not running, the connection string is wrong, or the DAPR component YAML is misconfigured. DAPR uses state store components to persist data — the actual backend is configured in component YAML files, not in application code.

**Resolution:**

1. Verify the state store backend is running:

    ```bash
    # Redis
    $ docker ps | grep redis
    $ redis-cli ping
    # Expected: PONG

    # PostgreSQL
    $ docker ps | grep postgres
    $ pg_isready -h localhost -p 5432
    ```

2. Check the DAPR state store component configuration. For local development, verify the component YAML in your DAPR components directory:

    ```yaml
    # Example: statestore-postgresql.yaml
    apiVersion: dapr.io/v1alpha1
    kind: Component
    metadata:
      name: statestore
    spec:
      type: state.postgresql
      metadata:
        - name: connectionString
          value: "host=localhost;port=5432;..."
    ```

3. Test connectivity to the backend directly to rule out network issues.

4. Consult the [DAPR Component Configuration Reference](dapr-component-reference.md) for backend-specific configuration details.

### Pub/Sub Message Loss

**Symptom:** Events are published by the Command API but subscribers never receive them. No errors appear in the publisher logs, but subscriber handlers are never invoked.

**Probable Cause:** The topic name does not match between publisher and subscriber, the subscriber is not registered, or DAPR component scoping restricts access. Hexalith.EventStore uses the topic naming pattern `{tenant}.{domain}.events` for event distribution.

**Resolution:**

1. Verify topic naming matches the expected pattern. The publisher sends to topics following the `{tenant}.{domain}.events` convention:

    ```text
    # Example: tenant "acme", domain "Counter"
    Topic: acme.Counter.events
    ```

2. Check that the subscriber application is registered to receive messages on the correct topic. Verify subscription configuration:

    ```yaml
    # Example: subscription-sample-counter.yaml
    apiVersion: dapr.io/v2alpha1
    kind: Subscription
    metadata:
      name: sample-counter-subscription
    spec:
      topic: "{tenant}.Counter.events"
      routes:
        default: /api/events
      pubsubname: pubsub
    ```

3. Verify DAPR component scoping allows both the publisher and subscriber to access the pub/sub component. Check that the `scopes` field in the component YAML includes both app IDs.

4. Inspect the dead-letter topic for failed deliveries. Failed messages route to `deadletter.{tenant}.{domain}.events` and include the full command payload, error details, and correlation ID:

    ```bash
    $ dapr logs --app-id eventstore | grep "deadletter"
    ```

5. Consult the [DAPR Component Configuration Reference](dapr-component-reference.md) for pub/sub backend configuration.

### Actor Activation Conflict

**Symptom:** Actor calls fail with concurrency errors or unexpected behavior when multiple requests target the same aggregate:

```text
Actor reentrant call not allowed for actor type AggregateActor
```

**Probable Cause:** Hexalith.EventStore uses DAPR actors (virtual actors that maintain state and process messages one at a time) with a single-writer model. Each aggregate is represented by a single actor instance, and reentrancy is disabled by design to guarantee event ordering. Concurrent calls to the same aggregate will be serialized, and conflicting operations may be rejected.

**Resolution:**

1. Understand the single-writer model: only one command is processed at a time per aggregate. This is by design to ensure event stream consistency.

2. If you see activation conflicts, check for concurrent calls to the same aggregate ID. Avoid sending multiple commands to the same aggregate simultaneously.

3. Verify DAPR actor configuration in the AppHost. The actor runtime settings control turn-based concurrency:

    ```bash
    # Check actor configuration
    $ dapr logs --app-id eventstore | grep "actor"
    ```

4. If you need to handle high-throughput scenarios, consider using the optimistic concurrency conflict handling endpoint (see [Command API Reference](../reference/command-api.md)).

### Component Configuration Mismatch

**Symptom:** DAPR logs show component loading errors at startup:

```text
error loading component statestore: component statestore is not initialized
```

**Probable Cause:** The DAPR component YAML file has syntax errors, references missing secrets, or specifies a wrong component type. DAPR components are configured via YAML files that define backends for state stores, pub/sub, and other building blocks.

**Resolution:**

1. Validate the YAML syntax of your component files. Common issues include incorrect indentation and missing required fields:

    ```bash
    # Kubernetes: validate manifest syntax client-side
    $ kubectl apply --dry-run=client -f <component.yaml>

    # Local/self-hosted: start DAPR with your resources path and inspect sidecar logs for load errors
    $ dapr run --app-id config-check --resources-path <components-path> -- dotnet --info
    ```

2. Verify the component type matches the installed backend. Available state store components in this project:

    | Component File | Type | Backend |
    |---------------|------|---------|
    | `statestore-postgresql.yaml` | `state.postgresql` | PostgreSQL |
    | `statestore-cosmosdb.yaml` | `state.azure.cosmosdb` | Azure Cosmos DB |

3. Check that all secret references resolve. If your component YAML references secrets, verify they exist:

    ```bash
    # Kubernetes
    $ kubectl get secret <secret-name> -o jsonpath='{.data}'
    ```

4. Verify component files are in the correct directory. For local development, DAPR loads components from `~/.dapr/components/` or the path configured in the Aspire AppHost.

5. Consult the [DAPR Component Configuration Reference](dapr-component-reference.md) for detailed per-backend configuration guidance.

### Internal Callers Receive 401 or Readiness Reports `dapr-app-channel-token` Unhealthy

**Symptom:** After an upgrade, Staging or Production service-invocation calls from allow-listed internal apps return `401 Unauthorized`. Alternatively, `/ready` reports the `dapr-app-channel-token` check as Unhealthy.

**Probable Cause:** This is a breaking upgrade step. Outside `Development`, the `dapr-caller-app-id` header alone no longer authenticates an internal caller. Each caller in `Authentication:DaprInternal:AllowedCallers` must present a `dapr-api-token` header that matches the gateway's `APP_API_TOKEN`. Readiness fails while callers are allow-listed and `APP_API_TOKEN` is missing. In `Development`, a configured token is also compared, so a sidecar with a different token is rejected.

**Resolution:**

1. Create one random token per receiving gateway. Supply it to the EventStore container as `APP_API_TOKEN`.
2. Give the receiving Dapr sidecar the same token. On Kubernetes, use the `dapr.io/app-token-secret` annotation. With self-hosted `daprd`, including Docker Compose, set its `APP_API_TOKEN` environment variable. On Azure Container Apps, the platform injects `APP_API_TOKEN` and the managed sidecar sends it; skip steps 1 and 2 and remove any user-defined `APP_API_TOKEN`. See [Kubernetes](deployment-kubernetes.md), [Docker Compose](deployment-docker-compose.md), and [Azure Container Apps](deployment-azure-container-apps.md).
3. If an environment admits no internal callers, leave `AllowedCallers` empty. Readiness then does not require the token.
4. Keep the application port private to its sidecar. The token authenticates only the sidecar-to-app channel; it does not replace mTLS or deny-by-default access control.

## Docker Compose Deployment Issues

These issues occur when deploying Hexalith.EventStore using Docker Compose. See the [Docker Compose Deployment Guide](deployment-docker-compose.md) for full setup instructions.

### Health Check Failures

**Symptom:** Containers restart repeatedly and show `unhealthy` status:

```bash
$ docker compose ps
# NAME         STATUS          PORTS
# eventstore   restarting      ...
```

**Probable Cause:** The health check endpoint is not ready within the configured interval, or dependency containers (Redis, PostgreSQL) have not started yet.

**Resolution:**

1. Check container logs for startup errors:

    ```bash
    $ docker compose logs eventstore
    $ docker compose logs -f  # Follow all container logs
    ```

2. Verify readiness endpoint paths match the approved Compose contract in `docker-compose.yml` (containers use Alpine images with `wget`, not `curl`, and orchestrator health checks probe `/ready` on port 8080):

    ```yaml
    healthcheck:
      test: ["CMD", "wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/ready"]
      interval: 10s
      timeout: 5s
      retries: 3
      start_period: 60s
    ```

3. Validate the rendered Compose file with `python3 deploy/probes.py docker --check` (see [Check application health before promotion](../operations/health-probes.md#render-and-verify-the-deployment)) so stale paths, ports, or sidecar flags fail before promotion.

4. Verify infrastructure containers (Redis, PostgreSQL, OpenBao, identity provider) are healthy before applications start, and use `condition: service_started` (not `service_healthy`) for peer application and sidecar `depends_on` edges so sidecars and peers can initialize without circular readiness deadlocks.

### Volume Mount Issues

**Symptom:** Data is not persisted between container restarts. State store data or configuration files disappear after `docker compose down && docker compose up`.

**Probable Cause:** Volume mounts are not configured correctly in `docker-compose.yml`, or file permissions prevent the container from writing to the mounted volume.

**Resolution:**

1. Verify volume definitions in `docker-compose.yml`:

    ```yaml
    volumes:
      - postgres-data:/var/lib/postgresql/data
    ```

2. Check that named volumes are defined at the top level of the compose file:

    ```yaml
    volumes:
      postgres-data:
    ```

3. If using bind mounts, verify the host directory exists and has correct permissions:

    ```bash
    $ ls -la /path/to/mount
    ```

4. Use `docker volume ls` and `docker volume inspect <name>` to verify volume state.

### Network Connectivity Issues

**Symptom:** Services cannot reach each other. You see connection refused or DNS resolution errors between containers:

```text
System.Net.Http.HttpRequestException: Connection refused (redis:6379)
```

**Probable Cause:** Docker network configuration is incorrect, or services are using `localhost` instead of container service names for inter-service communication.

**Resolution:**

1. Verify that all services are on the same Docker network:

    ```bash
    $ docker network ls
    $ docker network inspect <network-name>
    ```

2. Use service names (not `localhost`) for inter-container communication. Within Docker Compose, each service is reachable by its service name:

    ```yaml
    # Correct: use service name
    connectionString: "<postgres-service-connection-string>"

    # Wrong: localhost does not resolve to other containers
    connectionString: "<invalid-localhost-connection-string>"
    ```

3. Verify DNS resolution between containers:

    ```bash
    $ docker compose exec eventstore nslookup redis
    ```

### Keycloak Startup Issues

**Symptom:** Authentication fails in Docker Compose. Token validation errors appear in the Command API logs:

```text
IDX20803: Unable to obtain configuration from: 'http://security:8080/realms/hexalith/.well-known/openid-configuration'
```

**Probable Cause:** The Compose `security` service (implemented by Keycloak) is not initialized, the `hexalith` realm has not been imported, or the example host mapping `8180:8080` is incorrect. Inside Compose, services always use `security:8080`; `8180` is only the host-side published port in this example.

**Resolution:**

1. Verify Keycloak container health:

    ```bash
    $ docker compose ps security
    $ docker compose logs security
    ```

2. Check that the realm import file exists. The Aspire AppHost auto-imports realms from `src/Hexalith.EventStore.AppHost/KeycloakRealms/`:

    ```bash
    $ ls src/Hexalith.EventStore.AppHost/KeycloakRealms/
    # Expected: hexalith-realm.json
    ```

3. Verify the example Compose port mapping from host port 8180 to container target port 8080:

    ```bash
    $ curl http://localhost:8180/realms/hexalith/.well-known/openid-configuration
    ```

4. If Keycloak is not needed, disable it by setting the environment variable:

    ```bash
    $ EnableKeycloak=false aspire run --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive
    ```

For `aspire run`, the `security` endpoints use proxyless host ports. The AppHost prefers `8180` (HTTP) and `8543` (management), but walks forward to the next free port when one is already taken — do not treat `8180` as guaranteed. To read the actual values for a run, use `aspire wait security --non-interactive`, then inspect the `security` URLs with `aspire describe --format Json`.

### Keycloak Slow Startup

**Symptom:** Every `aspire run` (and every Tier 3 test run) waits ~20–30s for a fresh Keycloak container to boot and re-import the realm.

**Probable Cause:** By default the Keycloak container is non-persistent, so it cold-starts on each run. Aspire already runs it in `start-dev` mode, so there is no Quarkus build to optimize — the cost is the repeated cold-start itself. The security-enabled EventStore, admin server/UI, sample Blazor UI, and sample API resources wait for `security` to be healthy before starting (required to avoid OIDC-discovery races), so this boot is on their critical path.

**Resolution:** Wait for the fresh realm import and inspect `security` health through `aspire wait`/`aspire describe`. Persistent reuse is intentionally rejected: reusing an imported realm would retain credentials from an earlier run instead of the newly generated credential set. Tier 3 fixtures likewise generate and propagate new passwords for each topology.

## Kubernetes Deployment Issues

These issues occur when deploying to a Kubernetes cluster with the DAPR operator. See the [Kubernetes Deployment Guide](deployment-kubernetes.md) for full setup instructions.

### Pod Crash Loops

**Symptom:** Pods show `CrashLoopBackOff` status or `1/2` ready (application container running but DAPR sidecar failing):

```bash
$ kubectl get pods
# NAME                         READY   STATUS             RESTARTS
# eventstore-xxxxx             1/2     CrashLoopBackOff   5
```

**Probable Cause:** DAPR sidecar injection issues, missing ConfigMaps or Secrets, or container image pull failures.

**Resolution:**

1. Describe the pod to see events and error details:

    ```bash
    $ kubectl describe pod <pod-name>
    ```

2. Check the main application container logs:

    ```bash
    $ kubectl logs <pod-name> -c eventstore
    ```

3. Check the DAPR sidecar container logs:

    ```bash
    $ kubectl logs <pod-name> -c daprd
    ```

4. Verify DAPR annotations are correct on the deployment:

    ```yaml
    metadata:
      annotations:
        dapr.io/enabled: "true"
        dapr.io/app-id: "eventstore"
        dapr.io/app-port: "8080"
    ```

5. Check for missing ConfigMaps or Secrets referenced by the pod:

    ```bash
    $ kubectl get events --field-selector involvedObject.name=<pod-name>
    ```

### Image Pull Errors

**Symptom:** Pods show `ImagePullBackOff` or `ErrImagePull` status:

```bash
$ kubectl get pods
# NAME                         READY   STATUS             RESTARTS
# eventstore-xxxxx             0/2     ImagePullBackOff   0
```

**Probable Cause:** The immutable `@sha256:` OCI image-index digest is absent from the approved registry, the manifest specifies a blocked mutable tag or unreleased image, or the cluster lacks credentials to pull from the private registry.

**Resolution:**

1. Verify the exact immutable `@sha256:` digest matches the canonical `ReleaseIdentity` and compare requested image text against observed `status.containerStatuses[].imageID` (never fix pull failures by switching to `latest`, `staging-latest`, an unvalidated tag, or rejected `v3.94.1`):

    ```bash
    $ python3 deploy/images.py verify-provenance --evidence-dir /path/to/release-evidence --expected-digest "sha256:<64 lowercase hex>"
    $ kubectl describe pod <pod-name> | grep -E "Image:|Image ID:"
    ```

2. Check `imagePullSecrets` are configured on the deployment:

    ```yaml
    spec:
      imagePullSecrets:
        - name: registry-credentials
    ```

3. Verify the secret exists and contains valid credentials:

    ```bash
    $ kubectl get secret registry-credentials -o jsonpath='{.data.\.dockerconfigjson}' | base64 -d
    ```

4. Test registry access from outside the cluster to rule out image availability issues.

### ConfigMap and Secret Configuration

**Symptom:** The application starts but fails at runtime with missing configuration errors:

```text
System.InvalidOperationException: Configuration key 'Authentication:JwtBearer:Authority' is missing.
```

**Probable Cause:** Required ConfigMaps or Secrets are not created, or environment variable references in the deployment YAML do not match the actual Secret keys.

**Resolution:**

1. List available ConfigMaps and Secrets:

    ```bash
    $ kubectl get configmap
    $ kubectl get secret
    ```

2. Verify ConfigMap data contains the expected keys:

    ```bash
    $ kubectl get configmap <name> -o yaml
    ```

3. Verify Secret data (base64-encoded):

    ```bash
    $ kubectl get secret <name> -o jsonpath='{.data}'
    ```

4. Check that the deployment YAML correctly references the ConfigMap or Secret keys:

    ```yaml
    env:
      - name: Authentication__JwtBearer__Authority
        valueFrom:
          secretKeyRef:
            name: auth-config
            key: authority
    ```

### DAPR Operator Installation Issues

**Symptom:** DAPR annotations on pods are ignored. Sidecars are not injected, and DAPR components are not available.

**Probable Cause:** The DAPR operator is not installed on the Kubernetes cluster, or it is installed in a different namespace than expected.

**Resolution:**

1. Verify DAPR is installed on the cluster:

    ```bash
    $ dapr status -k
    # Expected: dapr-operator, dapr-sidecar-injector, dapr-placement, dapr-sentry all running
    ```

2. If DAPR is not installed on a staging/development cluster, install it via the CLI (for production clusters, install the DAPR control plane via Helm with the exact `@sha256:` image digests pinned in `deploy/immutable-image-matrix.yaml` and `deploy/dapr/qualification/runtime-lock-1.19.3.json`):

    ```bash
    # Staging/development-only quick install (production uses digest-pinned Helm overrides)
    $ dapr init -k
    ```

3. If DAPR is installed but sidecars are not injected, verify the `dapr-sidecar-injector` is running:

    ```bash
    $ kubectl get pods -n dapr-system
    ```

4. Check namespace annotations. Some configurations require enabling DAPR injection at the namespace level:

    ```bash
    $ kubectl get namespace <namespace> -o jsonpath='{.metadata.annotations}'
    ```

### Service Mesh Conflicts

**Symptom:** Intermittent connection failures between services, especially when a service mesh (Istio, Linkerd) is also deployed alongside DAPR.

**Probable Cause:** The service mesh mTLS (mutual TLS — encrypted communication between services) conflicts with DAPR's built-in mTLS. Both systems attempt to handle encryption and routing, causing interference.

**Resolution:**

1. Configure sidecar ordering to ensure DAPR initializes before the mesh proxy:

    ```yaml
    annotations:
      dapr.io/sidecar-order: "1"
    ```

2. Exclude DAPR ports from the service mesh:

    ```yaml
    # For Istio
    traffic.sidecar.istio.io/excludeOutboundPorts: "3500,50001"
    traffic.sidecar.istio.io/excludeInboundPorts: "3500,50001"
    ```

3. Consider disabling DAPR mTLS if the service mesh already provides encryption:

    ```bash
    $ dapr mtls -k disable
    ```

4. Consult the [DAPR documentation on service meshes](https://docs.dapr.io/concepts/faq/service-mesh/) for guidance on running Dapr alongside your specific mesh.

## Azure Container Apps Deployment Issues

These issues occur when deploying to Azure Container Apps (ACA). See the [Azure Container Apps Deployment Guide](deployment-azure-container-apps.md) for full setup instructions.

### Managed Identity Issues

**Symptom:** Access denied errors when the application tries to reach Azure resources (Key Vault, Cosmos DB, Service Bus):

```text
Azure.Identity.CredentialUnavailableException: ManagedIdentityCredential authentication unavailable.
```

**Probable Cause:** The system-assigned managed identity is not enabled on the Container App, or the necessary role assignments are missing.

**Resolution:**

1. Verify managed identity is assigned:

    ```bash
    $ az containerapp identity show --name eventstore --resource-group <rg>
    ```

2. Check role assignments for the managed identity:

    ```bash
    $ az role assignment list --assignee <identity-principal-id> --output table
    ```

3. Assign missing roles. Common roles needed:

    ```bash
    # Key Vault Secrets User
    $ az role assignment create \
        --assignee <principal-id> \
        --role "Key Vault Secrets User" \
        --scope /subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.KeyVault/vaults/<vault>

    # Cosmos DB account access
    $ az role assignment create \
        --assignee <principal-id> \
        --role "Cosmos DB Built-in Data Contributor" \
        --scope /subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.DocumentDB/databaseAccounts/<account>
    ```

### OpenBao Secret Store and Bootstrap Token Rotation Issues

**Symptom:** The `dapr-secretstore` readiness check reports `Unhealthy` (`store-unavailable`, `access-denied`, `generation-mismatch`, or `expired`), or `daprd` fails to initialize dependent components referencing `auth.secretStore: openbao`.

**Probable Causes:**

1. The OpenBao server version is below the advisory-patched floor (`>= 2.7.2` or `2.6.x >= 2.6.5`), or TLS verification (`skipVerify: "false"`) failed due to a missing/untrusted CA bundle.
2. The per-app DAPR `Configuration` (`spec.secrets.scopes`) or OpenBao HCL policy (`deploy/dapr/openbao/policies/<app-id>.hcl`) does not grant exact read access to the logical secret name (both `openbao` and `kubernetes` stores enforce `defaultAccess: deny`).
3. The OpenBao bootstrap token mounted at `vaultTokenMountPath` expired or was revoked.

**Resolution:**

1. Confirm the `openbao` component is loaded and scoped to the consuming app ID (`deploy/dapr/secretstore-openbao.yaml`).
2. Verify the secret map exists under `secret/data/dapr/<logicalName>` with the exact declared keys and non-secret `generation` marker matching `deploy/dapr/openbao-secret-contract.yaml`.
3. To rotate the OpenBao bootstrap token, perform a **controlled DAPR sidecar rollout/restart** with the replacement token mounted at `vaultTokenMountPath` (`secretstores.hashicorp.vault/v1` does not automatically reload rotated Vault tokens). Keep readiness false until component initialization and `dapr-secretstore` validation pass, then revoke the prior token.
4. Never bypass OpenBao by copying operational/application secrets into Kubernetes Secrets or falling back to plaintext configuration.

### Key Vault Access Issues (ACA-Specific — Nonconforming for AD-24)

**Symptom:** Secrets fail to load at startup, or you see 403 Forbidden errors when accessing Key Vault:

```text
Azure.RequestFailedException: Status: 403 (Forbidden) - Access denied
```

**Probable Cause:** The Container App's managed identity does not have the required Key Vault access policy or RBAC role.

**Resolution:**

1. Verify the access policy or RBAC assignment:

    ```bash
    # RBAC model
    $ az role assignment list --scope /subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.KeyVault/vaults/<vault> --output table

    # Access policy model
    $ az keyvault show --name <vault> --query "properties.accessPolicies"
    ```

2. If using RBAC, assign the `Key Vault Secrets User` role to the managed identity.

3. Check Key Vault firewall settings. If a firewall is enabled, add the Container App's outbound IP addresses:

    ```bash
    $ az containerapp show --name eventstore --resource-group <rg> --query "properties.outboundIpAddresses"
    ```

### ACR Authentication

**Symptom:** Container image pull failures in Azure Container Apps:

```text
Failed to pull image: unauthorized: authentication required
```

**Probable Cause:** The system-assigned managed identity does not have the `AcrPull` role on the Azure Container Registry.

**Resolution:**

1. Assign the `AcrPull` role to the managed identity:

    ```bash
    $ az role assignment create \
        --assignee <principal-id> \
        --role "AcrPull" \
        --scope /subscriptions/<sub>/resourceGroups/<rg>/providers/Microsoft.ContainerRegistry/registries/<registry>
    ```

2. Verify the role assignment:

    ```bash
    $ az role assignment list --assignee <principal-id> --scope <acr-scope> --output table
    ```

3. Ensure the Container App is configured to use the managed identity for image pulls:

    ```bash
    $ az containerapp registry set \
        --name eventstore \
        --resource-group <rg> \
        --server <registry>.azurecr.io \
        --identity system
    ```

### Environment Variable Injection

**Symptom:** Configuration values are missing at runtime despite being set in the Azure portal:

```text
System.InvalidOperationException: Configuration key 'Authentication:JwtBearer:Authority' is missing.
```

**Probable Cause:** ACA secrets or environment variables are not configured correctly, or the references in the revision template do not match the secret names.

**Resolution:**

1. List existing secrets:

    ```bash
    $ az containerapp secret list --name eventstore --resource-group <rg> --output table
    ```

2. Verify environment variable references in the revision template:

    ```bash
    $ az containerapp show --name eventstore --resource-group <rg> \
        --query "properties.template.containers[0].env"
    ```

3. Set or update secrets and environment variables:

    ```bash
    # Set a secret
    $ az containerapp secret set \
        --name eventstore \
        --resource-group <rg> \
        --secrets "jwt-authority=https://login.microsoftonline.com/<tenant>/v2.0"

    # Reference secret in environment variable
    $ az containerapp update \
        --name eventstore \
        --resource-group <rg> \
        --set-env-vars "Authentication__JwtBearer__Authority=secretref:jwt-authority"
    ```

### DAPR Managed Services

**Symptom:** DAPR components are not available in Azure Container Apps. The application cannot access state stores or pub/sub:

```text
ERR_DIRECT_INVOKE: app id eventstore not found
```

**Probable Cause:** DAPR is not enabled on the ACA environment, or component scoping does not include the application name. Azure Container Apps provides DAPR as a managed service — components are configured at the environment level.

**Resolution:**

1. Verify DAPR is enabled on the Container Apps environment:

    ```bash
    $ az containerapp env dapr-component list \
        --name <environment> \
        --resource-group <rg> \
        --output table
    ```

2. Enable DAPR on the Container App if not already enabled:

    ```bash
    $ az containerapp dapr enable \
        --name eventstore \
        --resource-group <rg> \
        --dapr-app-id eventstore \
        --dapr-app-port 8080
    ```

3. Verify component scoping matches the app name:

    ```bash
    $ az containerapp env dapr-component show \
        --name <environment> \
        --resource-group <rg> \
        --dapr-component-name statestore \
        --query "properties.scopes"
    ```

4. If components are missing, create them at the environment level following the [DAPR Component Configuration Reference](dapr-component-reference.md).

## Diagnostic Commands Reference

Use these commands to gather diagnostic information when troubleshooting issues across any environment.

### Quick Reference

| Area | Command | Purpose |
|------|---------|---------|
| Docker | `docker info` | Verify Docker daemon status |
| Docker | `docker compose ps` | Check container status |
| Docker | `docker compose logs <service>` | View container logs |
| Docker | `docker network inspect <name>` | Inspect network configuration |
| DAPR | `dapr --version` | Check DAPR CLI version |
| DAPR | `dapr status` | Verify DAPR runtime (local) |
| DAPR | `dapr status -k` | Verify DAPR runtime (Kubernetes) |
| DAPR | `dapr components -k` | List loaded components (Kubernetes) |
| DAPR | `dapr dashboard` | Open visual component dashboard |
| .NET | `dotnet --list-sdks` | List installed .NET SDKs |
| .NET | `dotnet --version` | Show active .NET SDK version |
| .NET | `dotnet nuget locals all --list` | Show NuGet cache locations |
| Kubernetes | `kubectl get pods` | List pod status |
| Kubernetes | `kubectl describe pod <name>` | Detailed pod information |
| Kubernetes | `kubectl logs <pod> -c daprd` | DAPR sidecar logs |
| Kubernetes | `kubectl get events --sort-by='.lastTimestamp'` | Recent cluster events |
| Azure | `az containerapp logs show --name <app> -g <rg>` | ACA application logs |
| Azure | `az containerapp revision list --name <app> -g <rg>` | List app revisions |

### Log Collection Commands

Collect logs for each environment to assist with troubleshooting:

```bash
# Local development (Aspire)
$ dotnet run --project src/Hexalith.EventStore.AppHost 2>&1 | tee aspire-logs.txt

# Docker Compose
$ docker compose logs --timestamps > docker-logs.txt 2>&1

# Kubernetes (all pods in namespace)
$ kubectl logs -l app=eventstore --all-containers --timestamps > k8s-logs.txt 2>&1

# Azure Container Apps
$ az containerapp logs show \
    --name eventstore \
    --resource-group <rg> \
    --type system \
    --follow > aca-logs.txt 2>&1
```

### Correlation ID Tracing

Hexalith.EventStore assigns a command correlation ID to every accepted command submission and an HTTP request correlation ID on gateway responses. Use them to trace a command through the processing pipeline:

1. **Find the correlation IDs.** For an accepted command, use `correlationId` from the `202 Accepted` response body to trace command processing and the gateway's `X-Correlation-ID` response header to trace the HTTP request; these values can differ. On synchronous `4xx`/`5xx` failures (which have no `202 Accepted` body), use the `X-Correlation-ID` response header or the ProblemDetails `correlationId` field.

2. **Search structured logs** across services — use the `202 Accepted` body's `correlationId` for downstream command-processing logs and `X-Correlation-ID` for gateway HTTP request logs:

    ```bash
    # Docker Compose
    $ docker compose logs | grep "<correlation-id>"

    # Kubernetes
    $ kubectl logs -l app=eventstore --all-containers | grep "<correlation-id>"
    ```

3. **Trace through OpenTelemetry spans** if you have a tracing backend (Zipkin, Jaeger) configured. The HTTP request ID (`X-Correlation-ID`) and command `correlationId` appear as span attributes across their respective processing stages.

4. **Check command status** using the `messageId` from the `202 Accepted` body or the URL in its `Location` header — poll status with `messageId`, never with a correlation ID (use the correlation ID for tracing). Generated hosts omit `Location` when the response has no `messageId` valid for the command's declared version, when hosting validation did not publish a valid declared version (`1` or `2`), or when the configured gateway status base is missing or unusable; in all of those cases, the generated host still returns `202 Accepted` with `Retry-After: 1` and never falls back to `correlationId` to build `Location`. When present, the status link always uses that `messageId`. If you have the `messageId` and know the gateway URL, poll `/api/v1/commands/status/{messageId}` on the gateway directly.

    Send exactly one scope header (`X-Hexalith-Tenant` or `X-Hexalith-Scope`). For either scope, the gateway returns `403 Forbidden` when the scope header is missing, combined, or repeated; when a request with a valid `messageId` includes a `tenant` or `tenantId` query parameter; or when any `eventstore:tenant` grant (including claims normalized from `tenants`, `tenant_id`, or `tid`) is invalid, uses the reserved `system` tenant, or duplicates another grant after case-insensitive normalization (even on platform-scoped requests).

    For a tenant-scoped command, send `X-Hexalith-Tenant` and use a bearer token authorized for the command's tenant.

    ```bash
    $ curl "http://localhost:8080/api/v1/commands/status/${MESSAGE_ID}" \
      -H "Authorization: Bearer ${TOKEN}" \
      -H "X-Hexalith-Tenant: ${TENANT_ID}"
    ```

    For a platform-scoped command, send `X-Hexalith-Scope: platform:tenants` (for the `tenants` domain) with the `tenants:read` permission or `X-Hexalith-Scope: platform:global-administrators` (for the `global-administrators` domain) with the `global-administrators:read` permission. Both the `X-Hexalith-Scope` header value and the `eventstore:permission` claim value are case-sensitive (`403 Forbidden` on mismatch), and querying with a valid platform scope that does not match the command's domain returns `404 Not Found`. The shared normalizer validates both canonical and alias inputs even when they occur together. Repeated permission values normalize to one exact value. Malformed restrictions are refused instead of being ignored.

5. **Inspect dead-letter topics** if the command failed. Dead-letter messages include the full command payload, error details, and the correlation ID:

    ```bash
    # Topic pattern: deadletter.{tenant}.{domain}.events
    $ dapr logs --app-id eventstore | grep "deadletter"
    ```

### Dead-Letter Topic Inspection

Failed commands route to dead-letter topics with the naming pattern `deadletter.{tenant}.{domain}.events`. Each dead-letter message contains:

- Full command payload
- Error message and stack trace
- Correlation ID
- Timestamp
- Source actor/processor identity

To inspect dead-letter messages by environment:

```bash
# Local development with Redis pub/sub
$ redis-cli PSUBSCRIBE "deadletter.*"

# Kubernetes with RabbitMQ
$ kubectl exec -it <rabbitmq-pod> -- rabbitmqctl list_queues | grep deadletter

# Azure Container Apps with Service Bus
$ az servicebus topic subscription list \
    --resource-group <rg> \
    --namespace-name <namespace> \
    --topic-name "deadletter.acme.Counter.events"
```

## Admin authorization returns 401 or 403

For a 401, verify the token issuer, audience, signature, signing algorithm and expiry. Check
the claim schema too. A string or array-valued `global_admin` is not a native boolean.
For a 403, check the exact permission and the explicit tenant on the request. A tenant grant
without `admin:read` or `command:replay` does not produce a tenant Admin role. A tenant-scoped
endpoint will not pick a tenant from the token or treat omission as all tenants, even for
global Admin. For cataloged platform reads, send the platform scope header and no tenant.
Use the bounded `X-Correlation-ID` from the response when investigating a refusal.

## Next Steps

- **Next:** [Security Model](security-model.md) — security configuration and access control troubleshooting
- **Related:** [Disaster Recovery Procedure](disaster-recovery.md) — backup strategies and recovery procedures per backend
- **Related:** [DAPR Component Configuration Reference](dapr-component-reference.md) — detailed component configuration per backend
- **Related:** [Deployment Progression Guide](deployment-progression.md) — how environments differ and when to use each
- **Related:** [Docker Compose Deployment Guide](deployment-docker-compose.md) — full Docker Compose setup instructions
- **Related:** [Kubernetes Deployment Guide](deployment-kubernetes.md) — Kubernetes deployment with DAPR operator
- **Related:** [Azure Container Apps Deployment Guide](deployment-azure-container-apps.md) — Azure PaaS deployment
- **Related:** [Prerequisites](../getting-started/prerequisites.md) — verify installation requirements
