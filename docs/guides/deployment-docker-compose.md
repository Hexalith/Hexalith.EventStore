[← Back to Hexalith.EventStore](../../README.md)

# Docker Compose Deployment Guide

Deploy the Hexalith.EventStore sample application to Docker Compose for a production-like topology on your local machine. This guide uses the .NET Aspire publisher to generate Docker Compose manifests, then adds DAPR sidecars for full event sourcing functionality. It is intended for operators and developers who have completed the [Quickstart Guide](../getting-started/quickstart.md) and want to run the system outside the local Aspire topology.

> **Prerequisites:** [Prerequisites](../getting-started/prerequisites.md) — Docker Desktop, .NET 11 SDK, DAPR CLI, Aspire CLI

## What You'll Deploy

The Docker Compose topology includes the Command API Gateway, the Counter sample domain service, DAPR sidecars for each service, and Redis (state store and pub/sub). Authentication is provided by an operator-managed external HTTPS OIDC provider; the run-only local Keycloak resource is never published.

```mermaid
flowchart TB
    Client([HTTP Client])
    Identity[External HTTPS<br/>OIDC Provider]

    subgraph DockerCompose["Docker Compose"]
        subgraph EventStoreGroup["eventstore network"]
            EventStore[Command API Gateway<br/>:8080]
            CmdSidecar(DAPR Sidecar<br/>eventstore)
        end

        subgraph SampleGroup["sample network"]
            Sample[Domain Service<br/>Counter Sample]
            SampleSidecar(DAPR Sidecar<br/>sample)
        end

        Redis[(Redis<br/>:6379)]
        Placement([DAPR Placement<br/>Service])

        Client -->|REST| EventStore
        EventStore --- CmdSidecar
        CmdSidecar -->|Service Invocation| SampleSidecar
        SampleSidecar --> Sample
        CmdSidecar -->|State Store| Redis
        CmdSidecar -->|Pub/Sub| Redis
        Placement -->|Actor Assignment| CmdSidecar
    end
    Client -.->|OIDC Tokens| Identity
```

<details>
<summary>Deployment topology text description</summary>

The diagram shows the Docker Compose deployment topology for Hexalith.EventStore.

An HTTP Client sends REST requests to the Command API Gateway container, which listens on port 8080. The Command API Gateway shares a network namespace with its DAPR Sidecar container (app-id: eventstore). The eventstore sidecar handles all infrastructure interactions: persisting events and actor state to the Redis container (port 6379) via the State Store building block, publishing domain events via the Pub/Sub building block (also backed by Redis), and invoking the sample domain service through DAPR Service Invocation.

The Counter Sample domain service runs in a separate container with its own DAPR Sidecar (app-id: sample). The sample sidecar receives service invocation calls from the eventstore sidecar and forwards them to the domain service. The sample domain service has zero infrastructure access — it cannot read or write to the state store or pub/sub.

A DAPR Placement Service container manages actor assignment, ensuring each aggregate identity is processed by exactly one actor instance at a time.

An operator-managed identity provider outside the Compose application provides OIDC authentication. The HTTP Client obtains JWT tokens from that provider before calling the Command API Gateway. Published non-Development deployments must provide the external HTTPS authority, issuer, audience, allowed algorithms, UI grant profiles, and distinct Sample/Admin UI credentials explicitly.

All containers run within the Docker Compose network boundary.

</details>

## Prerequisites

Before starting, ensure you have the following installed:

- **Docker Desktop** — running with at least 4 GB of memory allocated
- **.NET 11 SDK** — version 11.0.100 or later patch in the same feature band, including the .NET 11 ASP.NET Core runtime (`dotnet --version` to check)
- **DAPR CLI** — version 1.14 or later (`dapr --version` to check)
- **Aspire CLI** — install as a global tool if not already present:

    ```bash
    $ dotnet tool install -g Aspire.Cli
    ```

- **DAPR runtime initialized for Docker** — see the next section

## DAPR Runtime Setup for Docker

DAPR requires a one-time initialization that installs the DAPR placement service and default components into your Docker environment. This is different from `dapr init --slim`, which runs DAPR without Docker containers.

Initialize the full DAPR runtime:

```bash
$ dapr init
```

Verify the installation:

```bash
$ dapr --version
$ docker ps --filter "name=dapr"
```

You should see three DAPR containers running: `dapr_placement`, `dapr_zipkin`, and `dapr_redis`. The placement service is required for actor support — without it, aggregate actors cannot activate.

> **Note:** If you previously ran `dapr init --slim` (as used in the quickstart), you need to uninstall and reinitialize with the full runtime:
>
> ```bash
> $ dapr uninstall
> $ dapr init
> ```

## Generate Docker Compose Output

The Aspire AppHost includes a Docker Compose publisher that generates `docker-compose.yaml` and `.env` files from the Aspire topology definition.

```bash
$ env PUBLISH_TARGET=docker \
  Authentication__JwtBearer__Authority="${OIDC_AUTHORITY}" \
  Authentication__JwtBearer__Issuer="${OIDC_ISSUER}" \
  Authentication__JwtBearer__Audience="${OIDC_AUDIENCE}" \
  Authentication__JwtBearer__AllowedAlgorithms__0=RS256 \
  Authentication__JwtBearer__SampleUi__GrantType=password \
  Authentication__JwtBearer__SampleUi__Scope="${OIDC_SAMPLE_SCOPE}" \
  Authentication__JwtBearer__AdminUi__GrantType=client_credentials \
  Authentication__JwtBearer__AdminUi__Scope="${OIDC_ADMIN_SCOPE}" \
  "Parameters__external-sample-auth-client-id=${OIDC_SAMPLE_CLIENT_ID}" \
  "Parameters__external-sample-auth-username=${OIDC_SAMPLE_USERNAME}" \
  "Parameters__external-sample-auth-password=${OIDC_SAMPLE_PASSWORD}" \
  "Parameters__external-admin-auth-client-id=${OIDC_ADMIN_CLIENT_ID}" \
  "Parameters__external-admin-auth-client-secret=${OIDC_ADMIN_CLIENT_SECRET}" \
  aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o ./publish-output/docker
```

> **PowerShell (Windows):**
>
> ```powershell
> $env:PUBLISH_TARGET="docker"
> $env:Authentication__JwtBearer__Authority=$env:OIDC_AUTHORITY; $env:Authentication__JwtBearer__Issuer=$env:OIDC_ISSUER; $env:Authentication__JwtBearer__Audience=$env:OIDC_AUDIENCE; $env:Authentication__JwtBearer__AllowedAlgorithms__0="RS256"
> $env:Authentication__JwtBearer__SampleUi__GrantType="password"; $env:Authentication__JwtBearer__SampleUi__Scope=$env:OIDC_SAMPLE_SCOPE
> $env:Authentication__JwtBearer__AdminUi__GrantType="client_credentials"; $env:Authentication__JwtBearer__AdminUi__Scope=$env:OIDC_ADMIN_SCOPE
> Set-Item -Path 'Env:Parameters__external-sample-auth-client-id' -Value $env:OIDC_SAMPLE_CLIENT_ID
> Set-Item -Path 'Env:Parameters__external-sample-auth-username' -Value $env:OIDC_SAMPLE_USERNAME
> Set-Item -Path 'Env:Parameters__external-sample-auth-password' -Value $env:OIDC_SAMPLE_PASSWORD
> Set-Item -Path 'Env:Parameters__external-admin-auth-client-id' -Value $env:OIDC_ADMIN_CLIENT_ID
> Set-Item -Path 'Env:Parameters__external-admin-auth-client-secret' -Value $env:OIDC_ADMIN_CLIENT_SECRET
> $ aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o .\publish-output\docker
> ```

This generates:

- `publish-output/docker/docker-compose.yaml` — service definitions including `eventstore`, `sample`, and an Aspire dashboard; additional AppHost project resources are generated too. The run-only Keycloak `security` resource is not published; the explicit external OIDC inputs above are used instead
- `publish-output/docker/.env` — parameterized placeholders for container images, ports, and secrets

> **Important:** The generated `docker-compose.yaml` does **not** include DAPR sidecar containers. The `CommunityToolkit.Aspire.Hosting.Dapr` package is a local development orchestration tool — its DAPR configuration does not carry through to Docker Compose publishing. You must add DAPR sidecars manually, as described in the next sections.

### Expected Generated Structure

The Aspire publisher generates a compose file with this general structure (abbreviated):

```yaml
services:
    eventstore:
        image: ${EVENTSTORE_IMAGE}
        ports:
            - "8080:8080"
        environment:
            - ASPNETCORE_ENVIRONMENT=Production
            - Authentication__JwtBearer__Authority=${AUTH_AUTHORITY}
            # ... additional environment variables from .env

    # Staging/development-only sample service (excluded from production overlays)
    sample:
        image: ${SAMPLE_IMAGE}
        environment:
            - ASPNETCORE_ENVIRONMENT=Production

    # Aspire dashboard (staging/development-only; remove for production)
    docker-dashboard:
        image: ${DASHBOARD_IMAGE}
```

> **Note:** The Aspire SDK pinned in the [AppHost project](../../src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj) determines the exact fields and structure. Use the generated output for your deployment and configure an external OIDC provider. The generated file typically needs one change:
>
> 1. **Port mappings:** The generated file may use `expose` instead of `ports` for `eventstore`. Add `ports: ["8080:8080"]` to make the API accessible from the host.

### Customize for Production Use

To adapt the generated compose file for production deployment:

1. **Bind immutable image digests** in `.env` from a validated canonical `ReleaseIdentity` (e.g., `EVENTSTORE_IMAGE=registry.hexalith.com/eventstore@sha256:<64-hex-index-digest>`), remove unreleased/demo workloads (`eventstore-admin`, `eventstore-admin-ui`, `sample*`, `docker-dashboard`) from production overlays, and validate with `python3 deploy/images.py apply docker` and `check docker` — never deploy `latest`, `staging-latest`, SemVer-only tags, Git-SHA tags, or rejected `v3.94.1` in production (see [Pin immutable production container images](../operations/immutable-production-images.md))
2. **Add DAPR sidecar containers** as described in [Deploy the Application](#deploy-the-application)
3. **Swap DAPR components** from Redis to production backends (see [Configure DAPR Components](#configure-dapr-components))
4. **Configure external OIDC** instead of Keycloak (see [deploy/README.md](../../deploy/README.md#external-oidc-configuration-for-production) for environment variables)
5. **Remove the dashboard** service for production deployments
6. **Set secrets** via `.env` file (excluded from source control) or Docker secrets
7. **Review SignalR Redis isolation** before running more than one EventStore replica. Use a dedicated Redis backplane per isolation boundary, or set a safe `channelPrefix=...` only for an approved shared-Redis exception. See [Redis SignalR Channel Isolation](../operations/redis-signalr-channel-isolation.md).

## Deploy the Application

### Step 1: Prepare the DAPR Components Directory

Create directories for DAPR component definitions and sidecar configuration, then copy the local development files:

```bash
$ mkdir -p publish-output/docker/dapr-components
$ mkdir -p publish-output/docker/dapr-config
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/statestore.yaml publish-output/docker/dapr-components/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/operational-statestore.yaml publish-output/docker/dapr-components/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/pubsub.yaml publish-output/docker/dapr-components/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.yaml publish-output/docker/dapr-config/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.eventstore-admin.yaml publish-output/docker/dapr-config/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.sample.yaml publish-output/docker/dapr-config/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml publish-output/docker/dapr-components/
$ cp src/Hexalith.EventStore.AppHost/DaprComponents/subscription-sample-counter.yaml publish-output/docker/dapr-components/
```

> For production backends (PostgreSQL, RabbitMQ, etc.), copy from `deploy/dapr/` instead. See [Configure DAPR Components](#configure-dapr-components).
>
> **Important:** The local development DAPR component files are the authoritative local Aspire source for state-store metadata and use `{env:REDIS_HOST|127.0.0.1:6379}` for the Redis host. This environment variable substitution syntax is **not reliably resolved** by all DAPR runtime versions when running inside Docker Compose. After copying the component files, update `redisHost` values to use the Docker service name directly:
>
> ```yaml
> - name: redisHost
>   value: "redis:6379"
> ```
>
> Apply this change to every component file in your `dapr-components/` directory (at minimum `statestore.yaml`, `operational-statestore.yaml` and `pubsub.yaml`; also any optional `configstore.yaml` you add for dynamic domain service configuration — see [DAPR Component Reference: Configuration Store](dapr-component-reference.md#configuration-store)).

> Keep the actor store `statestore` scoped to `eventstore` alone. The gateway and Admin share `operational-statestore` for non-actor state. Preserve each file's database, `keyPrefix: "none"`, and actor settings.

### Step 2: Add DAPR Sidecar Containers

Save the following as a Compose override alongside the generated manifest.
Compose shares the network namespace without injecting Dapr ports. Set the
HTTP port on each application and use the same channel credential on the
gateway and its sidecar. Supply a distinct `SAMPLE_APP_API_TOKEN` to the sample
and its own sidecar only. Keep all six application listener variables in
`.env` at 8080. Supply the channel credential through your runtime environment.

```yaml
services:
    # ... (existing generated services above)
    eventstore:
        environment:
            DAPR_HTTP_PORT: "3500"
            APP_API_TOKEN: ${EVENTSTORE_APP_API_TOKEN}
    eventstore-admin:
        environment:
            DAPR_HTTP_PORT: "3500"
    eventstore-admin-ui:
        environment:
            DAPR_HTTP_PORT: "3500"
    sample:
        environment:
            DAPR_HTTP_PORT: "3500"
            APP_API_TOKEN: ${SAMPLE_APP_API_TOKEN}
    sample-api:
        environment:
            DAPR_HTTP_PORT: "3500"
    sample-blazor-ui:
        environment:
            DAPR_HTTP_PORT: "3500"

    eventstore-dapr:
        image: "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
        network_mode: "service:eventstore"
        depends_on:
            - eventstore
        environment:
            # daprd sends this token to the app as the dapr-api-token header.
            - APP_API_TOKEN=${EVENTSTORE_APP_API_TOKEN}
        volumes:
            - ./dapr-components:/components
            - ./dapr-config:/config
        command:
            [
                "./daprd",
                "--app-id",
                "eventstore",
                "--app-port",
                "8080",
                "--app-protocol", "http",
                "--enable-app-health-check",
                "--app-health-check-path", "/alive",
                "--app-health-probe-interval", "5",
                "--app-health-probe-timeout", "500",
                "--app-health-threshold", "3",
                "--placement-host-address",
                "placement:50006",
                "--resources-path",
                "/components",
                "--config",
                "/config/accesscontrol.yaml",
            ]

    eventstore-admin-dapr:
        image: "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
        network_mode: "service:eventstore-admin"
        depends_on:
            - eventstore-admin
        volumes:
            - ./dapr-components:/components
            - ./dapr-config:/config
        command:
            [
                "./daprd",
                "--app-id",
                "eventstore-admin",
                "--app-port",
                "8080",
                "--app-protocol", "http",
                "--enable-app-health-check",
                "--app-health-check-path", "/alive",
                "--app-health-probe-interval", "5",
                "--app-health-probe-timeout", "500",
                "--app-health-threshold", "3",
                "--resources-path",
                "/components",
                "--config",
                "/config/accesscontrol.eventstore-admin.yaml",
            ]

    sample-dapr:
        image: "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
        network_mode: "service:sample"
        environment:
            APP_API_TOKEN: ${SAMPLE_APP_API_TOKEN}
        depends_on:
            - sample
        volumes:
            - ./dapr-components:/components
            - ./dapr-config:/config
        command:
            [
                "./daprd",
                "--app-id",
                "sample",
                "--app-port",
                "8080",
                "--app-protocol", "http",
                "--enable-app-health-check",
                "--app-health-check-path", "/alive",
                "--app-health-probe-interval", "5",
                "--app-health-probe-timeout", "500",
                "--app-health-threshold", "3",
                "--placement-host-address",
                "placement:50006",
                "--resources-path",
                "/components",
                "--config",
                "/config/accesscontrol.sample.yaml",
            ]

    eventstore-admin-ui-dapr:
        image: "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
        network_mode: "service:eventstore-admin-ui"
        depends_on: [eventstore-admin-ui]
        command: ["./daprd", "--app-id", "eventstore-admin-ui", "--app-port", "8080", "--app-protocol", "http"]

    sample-api-dapr:
        image: "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
        network_mode: "service:sample-api"
        depends_on: [sample-api]
        command: ["./daprd", "--app-id", "sample-api", "--app-port", "8080", "--app-protocol", "http"]

    sample-blazor-ui-dapr:
        image: "ghcr.io/dapr/daprd@sha256:7ee4d4f85557d1fc516b160d7f45b10da6a2a494ff10eda514b0f3d191c6d25f"
        network_mode: "service:sample-blazor-ui"
        depends_on: [sample-blazor-ui]
        command: ["./daprd", "--app-id", "sample-blazor-ui", "--app-port", "8080", "--app-protocol", "http"]

    placement:
        image: "ghcr.io/dapr/placement@sha256:5f69b6068fa77c01be1978632924b782fde46b2464030ac290e32cc75b0dc1ac"
        ports:
            - "50006:50006"
        command: ["./placement", "-port", "50006"]

    # Staging/development-only Redis service: AD-26 excludes Redis from production profiles;
    # `deploy/images.py apply docker` strips this service when rendering production overlays.
    redis:
        image: "docker.io/library/redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"
        ports:
            - "6379:6379"
```

> **Note:** The `network_mode: "service:eventstore"` directive makes the DAPR sidecar share the same network namespace as the application container. This means the sidecar is accessible at `localhost:3500` from inside the application container — exactly how DAPR expects to communicate.

### Step 2b: Register Domain Services for the Sample

The Counter sample domain service registration is only configured in `appsettings.Development.json`. Since Docker Compose runs in Production mode, you must add the registration via environment variables on the `eventstore` service:

```yaml
services:
    eventstore:
        environment:
            # ... (existing environment variables)
            # Counter sample domain service registration
            EventStore__DomainServices__Registrations__tenant-a|counter|v1__AppId: "sample"
            EventStore__DomainServices__Registrations__tenant-a|counter|v1__MethodName: "process"
            EventStore__DomainServices__Registrations__tenant-a|counter|v1__TenantId: "tenant-a"
            EventStore__DomainServices__Registrations__tenant-a|counter|v1__Domain: "counter"
            EventStore__DomainServices__Registrations__tenant-a|counter|v1__Version: "v1"
```

> **Note:** In production, domain service registrations should be managed via the DAPR config store rather than environment variables. See the architecture documentation for the config store registration pattern.

### Step 3: Configure Environment Variables

Edit the `.env` file in `publish-output/docker/` to set required values. For production overlays, set `EVENTSTORE_IMAGE` to the exact immutable OCI image-index digest (`repository@sha256:<64 lowercase hex>`) verified against the canonical `ReleaseIdentity` and validate with `python3 deploy/images.py check docker-env --evidence-dir /path/to/release-evidence`:

```bash
# Production gateway image: exact validated ReleaseIdentity OCI image-index digest
EVENTSTORE_IMAGE=registry.hexalith.com/eventstore@sha256:<validated-release-identity-index-digest>

# Staging/development-only Redis defaults (AD-26 excludes Redis from production profiles)
REDIS_HOST=redis:6379
REDIS_PASSWORD=

# Staging/development-only SignalR Redis backplane option (AD-26 excludes Redis from
# production profiles). Prefer a dedicated Redis endpoint per non-production boundary;
# if Redis is shared, include a non-empty sanitized channelPrefix value.
EVENTSTORE_SIGNALR_REDIS=redis-signalr:6379,channelPrefix=hesr.local.eventstore.compose

# External production authentication contract. Keep these consistent with the
# values supplied to `aspire publish`; the authority must use HTTPS.
AUTH_AUTHORITY=https://identity.example.com/realms/hexalith
AUTH_ISSUER=https://identity.example.com/realms/hexalith
AUTH_AUDIENCE=hexalith-eventstore
AUTH_ALLOWED_ALGORITHM=RS256

# EventStore internal app-channel token (random, per gateway). Pass it as
# APP_API_TOKEN to both the eventstore container and the eventstore-dapr sidecar.
EVENTSTORE_APP_API_TOKEN=
```

> **Breaking upgrade step: internal app-channel token.** Outside `Development`, EventStore no longer admits an internal Dapr caller from the `dapr-caller-app-id` header alone. A caller listed in `Authentication:DaprInternal:AllowedCallers` must also present a `dapr-api-token` header that matches the gateway's `APP_API_TOKEN`. While callers are allow-listed and the secret is missing, the `dapr-app-channel-token` readiness check reports Unhealthy. Before you upgrade a non-Development Compose deployment, set `EVENTSTORE_APP_API_TOKEN`. Add `APP_API_TOKEN=${EVENTSTORE_APP_API_TOKEN}` to the `environment` of the generated `eventstore` service and of `eventstore-dapr`, as described in Step 2. Until both containers have it, existing internal callers receive `401 Unauthorized`. In `Development`, a configured token is also compared.

#### Staging/Development-Only Local Builds

Build local demonstration container images from source using the .NET SDK container publishing feature (no Dockerfile required). Local tag builds are for staging/development only and never satisfy production `ReleaseIdentity` validation:

```bash
# Staging/development-only local builds (never production)
$ SOURCE_SHA="$(git rev-parse HEAD)"; RELEASE_VERSION=0.0.0-local.1; CREATED="$(date -u '+%Y-%m-%dT%H:%M:%SZ')"
$ SOURCE_URL="https://github.com/Hexalith/Hexalith.EventStore/commit/$SOURCE_SHA"
$ dotnet publish src/Hexalith.EventStore/Hexalith.EventStore.csproj --os linux --arch x64 -t:PublishContainer -p:ContainerRegistry= -p:ContainerRepository=hexalith-eventstore -p:ContainerImageTag="$RELEASE_VERSION" -p:ContainerProvenanceSourceSha="$SOURCE_SHA" -p:ContainerProvenanceReleaseVersion="$RELEASE_VERSION" -p:ContainerProvenanceCreated="$CREATED" -p:ContainerProvenanceReleaseUrl="$SOURCE_URL"
$ dotnet publish samples/Hexalith.EventStore.Sample/Hexalith.EventStore.Sample.csproj --os linux --arch x64 -t:PublishContainer -p:ContainerRegistry= -p:ContainerRepository=hexalith-sample -p:ContainerImageTag="$RELEASE_VERSION" -p:ContainerProvenanceSourceSha="$SOURCE_SHA" -p:ContainerProvenanceReleaseVersion="$RELEASE_VERSION" -p:ContainerProvenanceCreated="$CREATED" -p:ContainerProvenanceReleaseUrl="$SOURCE_URL"
```

All three provenance properties are mandatory and become the image's exact source,
revision, documentation, release URL, version, and creation-time labels.

### Step 4: Start the Application

Navigate to the publish output directory and start the containers:

```bash
$ cd publish-output/docker
$ docker compose up -d
```

Watch the logs to verify all services start successfully:

```bash
$ docker compose logs -f
```

Look for these key log messages:

- `eventstore-dapr` — `component loaded. name: statestore` and `component loaded. name: pubsub`
- `eventstore` — `Now listening on: http://[::]:8080`
- `placement` — `placement service started`

Press `Ctrl+C` to stop following logs.

## Configure DAPR Components

The default deployment uses Redis for both the state store and pub/sub. For production, swap to enterprise-grade backends by replacing the DAPR component YAML files in the `dapr-components/` directory.

### State Store Backend Selection

| Backend         | Config Source                            | Use Case                           |
| --------------- | ---------------------------------------- | ---------------------------------- |
| Redis           | `DaprComponents/statestore.yaml`         | Local development, prototyping     |
| PostgreSQL      | `deploy/dapr/statestore-postgresql.yaml` | Production with ACID transactions  |
| Azure Cosmos DB | `deploy/dapr/statestore-cosmosdb.yaml`   | Global distribution, elastic scale |

### Pub/Sub Backend Selection

| Backend           | Config Source                        | Use Case                          |
| ----------------- | ------------------------------------ | --------------------------------- |
| Redis Streams     | `DaprComponents/pubsub.yaml`         | Local development, prototyping    |
| RabbitMQ          | `deploy/dapr/pubsub-rabbitmq.yaml`   | Production, flexible routing      |
| Kafka             | `deploy/dapr/pubsub-kafka.yaml`      | High throughput, log-based        |
| Azure Service Bus | `deploy/dapr/pubsub-servicebus.yaml` | Native Azure, enterprise features |

To swap backends, copy the desired production component files into `dapr-components/`, set the required environment variables in `.env`, and restart:

```bash
$ cp deploy/dapr/statestore-postgresql.yaml publish-output/docker/dapr-components/statestore.yaml
$ cp deploy/dapr/pubsub-rabbitmq.yaml publish-output/docker/dapr-components/pubsub.yaml
$ docker compose restart eventstore-dapr eventstore-admin-dapr sample-dapr
```

For per-backend environment variables and connection string formats, see [deploy/README.md](../../deploy/README.md#per-backend-configuration).

### SignalR Redis Backplane Isolation

The Redis configured in DAPR component YAML is for EventStore state, pub/sub,
and configuration components. The SignalR Redis backplane is configured
separately by `EventStore:SignalR:BackplaneRedisConnectionString` or
`EVENTSTORE_SIGNALR_REDIS`.

Docker Compose deployments that scale `eventstore` beyond one replica need a
SignalR backplane if all replicas must distribute projection-change signals.
For production-like Docker Compose, prefer a Redis endpoint dedicated to the
environment/application boundary:

```bash
EVENTSTORE_SIGNALR_REDIS=redis-signalr:6379
```

When the same Redis server is intentionally shared by multiple EventStore
boundaries, add a sanitized StackExchange.Redis channel prefix:

```bash
EVENTSTORE_SIGNALR_REDIS=redis-shared:6379,channelPrefix=hesr.test.eventstore.compose
```

Do not use the prefix as tenant authorization. Hub authorization, query
authorization, JWT claims, and DAPR access control still enforce tenant access.
Record runtime evidence according to [Redis SignalR Channel Isolation](../operations/redis-signalr-channel-isolation.md).

## Where Is My Data?

Event data is physically stored in whatever backend the DAPR state store component points to. The application code never accesses the backend directly — all reads and writes go through DAPR's state management API.

### Redis (Default)

Events, snapshots, and actor state are stored as Redis keys following the composite key pattern:

- **Event streams:** `eventstore||{tenant}||{domain}||{aggregateId}||events||{sequenceNumber}`
- **Snapshots:** `eventstore||{tenant}||{domain}||{aggregateId}||snapshot`
- **Actor state:** `eventstore||{tenant}||{domain}||{aggregateId}||actor`
- **Command status:** `eventstore||{tenant}||{domain}||{aggregateId}||status||{correlationId}` (24-hour TTL)
- **Idempotency records:** `eventstore||{tenant}||{domain}||{aggregateId}||idempotency||{causationId}`

Inspect Redis keys while the system is running:

```bash
$ docker compose exec redis redis-cli KEYS "*"
```

### PostgreSQL

When using the PostgreSQL state store, DAPR creates a `state` table in the configured database. Each key-value pair becomes a row with columns for `key`, `value` (JSONB), `etag`, and `expiredate`.

```bash
$ docker exec -it postgres psql -U dapr -d eventstore -c "SELECT key FROM state WHERE key LIKE 'eventstore||%' LIMIT 10;"
```

### Azure Cosmos DB

Events are stored as documents in the configured Cosmos DB container. Each document contains `id` (the composite key), `value` (the serialized state), and `_etag` for optimistic concurrency.

## Verify System Health

Use the [workload probe matrix and renderer](../operations/health-probes.md) to
apply and verify health settings across the complete publish graph before promotion.
The examples below show only part of the graph.

Once the containers are running, verify the system is healthy using the built-in health check endpoints.

### Full Health Check

```bash
$ curl -s http://localhost:8080/health
```

> **PowerShell:**
>
> ```powershell
> $ Invoke-RestMethod -Uri "http://localhost:8080/health"
> ```

Expected response (HTTP 200): `Healthy`

> **Note:** The default ASP.NET Core health check response is a plain text status string. To get detailed JSON with individual check results, configure the health check response writer in the application (see `ServiceDefaults/Extensions.cs`).

### Liveness Probe

```bash
$ curl -s -o /dev/null -w "%{http_code}" http://localhost:8080/alive
```

Returns `200` if the application process is responsive. Use this for orchestrator liveness. Compose observes `/ready`.

### Readiness Probe

```bash
$ curl -s http://localhost:8080/ready
```

Returns `200` when the application is ready to accept traffic (all `"ready"`-tagged health checks pass). Returns `503` if any readiness check fails. Use this for load balancer health checks.

> **Health status codes:** `Healthy` and `Degraded` both return HTTP 200. `Unhealthy` returns HTTP 503. A degraded pub/sub or config store does not prevent the system from accepting commands — the gateway also requires placement, declared secrets, the route catalog and the active writer protocol.

## Send a Test Command

Verify the full command processing pipeline by submitting a test command.

### Get an Access Token

Request a token from the operator-managed external OIDC provider. This example uses the Admin client-credentials profile supplied during publishing; the client must be authorized for the configured EventStore audience and Admin scope.

```bash
$ TOKEN=$(curl --fail --silent --show-error -X POST "${OIDC_TOKEN_ENDPOINT}" \
  -d "grant_type=client_credentials" \
  -d "client_id=${OIDC_ADMIN_CLIENT_ID}" \
  -d "client_secret=${OIDC_ADMIN_CLIENT_SECRET}" \
  -d "scope=${OIDC_ADMIN_SCOPE}" | jq -er '.access_token | select(type == "string" and length > 0)')
```

> **PowerShell:**
>
> ```powershell
> $response = Invoke-RestMethod -Method Post -Uri $env:OIDC_TOKEN_ENDPOINT -Body @{grant_type="client_credentials"; client_id=$env:OIDC_ADMIN_CLIENT_ID; client_secret=$env:OIDC_ADMIN_CLIENT_SECRET; scope=$env:OIDC_ADMIN_SCOPE}
> $TOKEN = $response.access_token
> if ([string]::IsNullOrWhiteSpace($TOKEN)) { throw "The OIDC provider returned no access token." }
> ```

The Sample UI uses its separately supplied password-grant identity and scope. Do not reuse Sample UI credentials for Admin UI or operator access. `EnableKeycloak=false` affects only local run mode: the AppHost still enables authentication and uses a generated per-run symmetric key shared only with its local issuers and validators. Published deployments always use the explicit external-identity contract.

### Submit a Command

```bash
$ curl -s -X POST http://localhost:8080/api/v1/commands \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "tenant": "tenant-a",
    "domain": "counter",
    "aggregateId": "counter-1",
    "commandType": "IncrementCounter",
    "payload": {}
  }'
```

> **PowerShell:**
>
> ```powershell
> $body = '{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","commandType":"IncrementCounter","payload":{}}'
> $ Invoke-RestMethod -Method Post -Uri "http://localhost:8080/api/v1/commands" -Headers @{Authorization="Bearer $token"} -ContentType "application/json" -Body $body
> ```

Expected response (HTTP 202 Accepted):

```json
{
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890"
}
```

### Verify the Event Was Produced

Check that the event was persisted to the state store:

```bash
$ docker compose exec redis redis-cli KEYS "*counter-1*"
```

You should see keys for the event stream, idempotency record, and aggregate metadata — confirming the command was processed and an event was stored.

## Resource Requirements

Estimated resource requirements for running the full Docker Compose topology on a local machine:

| Component                    | CPU            | Memory      | Storage                         |
| ---------------------------- | -------------- | ----------- | ------------------------------- |
| Command API Gateway          | 0.5 core       | 256 MB      | Minimal                         |
| Counter Sample               | 0.25 core      | 128 MB      | Minimal                         |
| DAPR Sidecar (eventstore)    | 0.25 core      | 128 MB      | Minimal                         |
| DAPR Sidecar (sample)        | 0.1 core       | 64 MB       | Minimal                         |
| DAPR Placement Service       | 0.1 core       | 64 MB       | Minimal                         |
| Redis                        | 0.25 core      | 256 MB      | 1 GB+ (depends on event volume) |
| **Total**                    | **~1.5 cores** | **~900 MB** | **~1 GB**                       |

### Performance Expectations

- Command submission latency: <50 ms p99
- End-to-end command lifecycle: <200 ms p99
- DAPR sidecar overhead: ~1–2 ms per building block call
- Default DAPR sidecar call timeout: 5 seconds
- Snapshot frequency: every 100 events (keeps rehydration to ≤102 reads)

> **Tip:** Allocate at least 4 GB of memory to Docker Desktop. With 2 GB, Redis or application containers may be killed by the OOM reaper under load.

## Backend Swap

One of DAPR's core benefits is infrastructure portability. You can switch from Redis to PostgreSQL (or any other supported backend) with zero code changes — only DAPR component YAML files change.

### Example: Redis to PostgreSQL

1. Add a PostgreSQL container to `docker-compose.yaml`:

    ```yaml
    services:
        postgres:
            image: "docker.io/library/postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636"
            ports:
                - "5432:5432"
            environment:
                POSTGRES_USER: dapr
                POSTGRES_PASSWORD: ${POSTGRES_PASSWORD}
                POSTGRES_DB: eventstore
            volumes:
                # PostgreSQL 18+ requires mounting /var/lib/postgresql (not /var/lib/postgresql/data)
                - pgdata:/var/lib/postgresql

    volumes:
        pgdata:
    ```

2. Replace the state store component:

    ```bash
    $ cp deploy/dapr/statestore-postgresql.yaml publish-output/docker/dapr-components/statestore.yaml
    ```

3. Set the connection string in `.env`:

    ```bash
    POSTGRES_CONNECTION_STRING=${POSTGRES_CONNECTION_STRING_FROM_SECRET_STORE}
    ```

4. Restart the DAPR sidecars to pick up the new component:

    ```bash
    $ docker compose restart eventstore-dapr eventstore-admin-dapr sample-dapr
    ```

5. Verify the swap by sending a test command and checking PostgreSQL:

    ```bash
    $ docker exec -it postgres psql -U dapr -d eventstore -c "SELECT key FROM state LIMIT 5;"
    ```

No application code was modified. The Command API Gateway and Counter sample domain service are unchanged — only the DAPR component configuration changed.

For the full list of supported backends and their environment variables, see [deploy/README.md](../../deploy/README.md#backend-compatibility-matrix).

## Troubleshooting

### Port Conflicts

**Symptom:** `docker compose up` fails with `bind: address already in use`.

**Fix:** Check for processes using the conflicting ports:

```bash
$ lsof -i :8080   # Command API Gateway
$ lsof -i :6379   # Redis
```

Stop conflicting processes or change port mappings in `docker-compose.yaml`.

> **Note:** The `dapr init` command creates its own Redis container (`dapr_redis`) on port 6379. If you have port conflicts with Redis, either remove the host port mapping from your `redis` service in the compose file (DAPR sidecars reach Redis via Docker DNS, not host ports) or stop the DAPR Redis container: `docker stop dapr_redis`.

### DAPR Sidecar Timeout

**Symptom:** The application starts but commands fail with timeout errors. Health check shows `dapr-sidecar: Unhealthy`.

**Causes:**

- DAPR placement service is not running — verify the `placement` container is running: `docker compose ps placement`
- Component YAML files have syntax errors — check sidecar logs: `docker compose logs eventstore-dapr`
- Redis is not reachable from the sidecar — verify `redis` container is running and `REDIS_HOST` is set to `redis:6379` (Docker service name, not `localhost`)

### Container Networking

**Symptom:** DAPR sidecars cannot reach Redis or other services.

**Fix:** Ensure all services are on the same Docker Compose network. By default, `docker compose` creates a network for all services defined in the same file. If using `network_mode: "service:eventstore"`, the sidecar inherits the network of the application container.

Verify connectivity:

```bash
$ docker compose exec eventstore-dapr wget -qO- http://redis:6379 || echo "Connection refused (expected for raw Redis)"
```

### State Store Component Not Loading

**Symptom:** `dapr-statestore: Unhealthy` in health check.

**Fix:** Check sidecar logs for component loading errors:

```bash
$ docker compose logs eventstore-dapr | grep -i "component"
```

Common causes:

- YAML syntax error in the component file
- Missing environment variables referenced by `{env:VARIABLE_NAME}`
- Component scoping excludes the app-id (the `scopes` list must include `eventstore`)

### External OIDC Token Errors

**Symptom:** `401 Unauthorized` when calling the Command API Gateway.

**Fix:**

- Verify `${OIDC_AUTHORITY}/.well-known/openid-configuration` is reachable over HTTPS and reports the configured issuer.
- Ensure `Authentication__JwtBearer__Authority`, `Issuer`, `Audience`, and `AllowedAlgorithms` exactly match the provider and token contract.
- Confirm the Admin client is authorized for `${OIDC_ADMIN_SCOPE}` and that the access token is current.

## Next Steps

- **Next:** [Kubernetes Deployment Guide](deployment-kubernetes.md) — deploy to a Kubernetes cluster with DAPR operator and Helm charts
- **Related:** [Deployment Configuration Reference](../../deploy/README.md) — full backend compatibility matrix and per-backend environment variables
- **Related:** [Architecture Overview](../concepts/architecture-overview.md) — understand the system topology and DAPR building blocks
- **Related:** [Quickstart Guide](../getting-started/quickstart.md) — run the system locally with Aspire (no Docker Compose)
