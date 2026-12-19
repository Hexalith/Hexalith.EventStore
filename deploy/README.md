# Deployment Configuration

This directory retains EventStore Dapr requirements, component templates and historical provider examples. Hexalith.Platform owns concrete backend/component selection within the approved profile, shared infrastructure composition and lifecycle, provisioning, and deployment/backup/restore execution. EventStore owns backend-neutral module semantics and Dapr-path acceptance assertions. A backend/runtime/component change requires the applicable compatibility, qualification and separately authorized migration work; exchanging YAML does not establish equivalent guarantees or a zero-redeployment result. The compatibility tables and commands below describe template/example coverage, not current production eligibility or deployment authority. Story 5.9 reconciles them against Platform's accepted rendered/loaded profile; AD-26 and the existing release/deployment gates remain binding.

## Directory Structure

```text
deploy/
  dapr/
    statestore-postgresql.yaml    # PostgreSQL state store (production)
    statestore-cosmosdb.yaml      # Azure Cosmos DB state store (production)
    pubsub-rabbitmq.yaml          # RabbitMQ pub/sub (production)
    pubsub-kafka.yaml             # Kafka pub/sub (production)
    pubsub-servicebus.yaml        # Azure Service Bus pub/sub (production)
    resiliency.yaml               # Production resiliency policies
    accesscontrol.yaml            # EventStore access control (deny-by-default)
    accesscontrol.eventstore-admin.yaml # Admin.Server access control (deny-by-default)
    accesscontrol.sample.yaml     # Sample domain-service access control (deny-by-default)
    subscription-sample-counter.yaml       # Sample subscription template
```

## Projection notification migration

Before upgrading a deployment that used Dapr projection notifications, set
`EventStore__ProjectionChanges__Transport=Direct` or remove the override to use
the default. Remove the old `projection-changed` Subscription and any custom
subscriptions to `/projections/changed` from deployment inputs and existing
sidecars. This includes exact-topic subscriptions. The gateway rejects `PubSub`
at startup and no longer advertises a projection notification subscription.
Dapr projection notification distribution is not supported. Keep domain-event
pub/sub components, subscriptions, and app-health configuration unchanged.
The optional SignalR Redis backplane remains available where supported.

## Backend Compatibility Matrix

### State Store Backends

| Backend         | DAPR Component Type    | Config File                  | Key Features                       |
| --------------- | ---------------------- | ---------------------------- | ---------------------------------- |
| Redis           | `state.redis`          | (local only)                 | Fast, simple setup                 |
| PostgreSQL      | `state.postgresql`     | `statestore-postgresql.yaml` | ACID transactions, range queries   |
| Azure Cosmos DB | `state.azure.cosmosdb` | `statestore-cosmosdb.yaml`   | Global distribution, elastic scale |

All state store backends support: ETag optimistic concurrency, actor state store, composite key pattern `{tenant}||{domain}||{aggregateId}`.

### Pub/Sub Backends

All pub/sub rows use CloudEvents 1.0 and per-tenant-per-domain topics. EventStore's durable guarantee is persist-first plus unpublished-event drain recovery. Backend delivery, ordering, and subscriber dead-letter behavior depend on the selected component and must be proven separately.

| Backend | DAPR Component Type | Config File | Required settings | Ordering boundary | Dead-letter capability | Claim status |
| --- | --- | --- | --- | --- | --- | --- |
| Redis Streams | `pubsub.redis` | Local AppHost only | scoped publish/subscribe grants | EventStore sequence order is proven; broker/subscriber order is local Redis proof only | Subscriber acknowledges after Operations retention | `proven` for local Redis publish and drain recovery |
| RabbitMQ | `pubsub.rabbitmq` | `pubsub-rabbitmq.yaml` | `durable=true`, `deletedWhenUnused=false`, `enableDeadLetter=true`, production subscriber scopes | EventStore sequence order persists; RabbitMQ delivery order depends on topology and consumers | Subscriber acknowledges after Operations retention; DLX retains explicit drops | `configured`, live proof required |
| Kafka | `pubsub.kafka` | `pubsub-kafka.yaml` | `brokers`, `authType`, `enableDeadLetter=true`, production subscriber scopes | Per-partition order requires a stable partition key; EventStore does not emit `partitionKey`/`__key` yet | Subscriber acknowledges after Operations retention; no component route | `configured`; partition ordering `not proven` |
| Azure Service Bus | `pubsub.azure.servicebus.topics` | `pubsub-servicebus.yaml` | connection string or Azure identity, `enableDeadLetter=true`, production subscriber scopes, pre-created topics | Ordered delivery requires session-enabled topology and stable `SessionId`; EventStore does not emit `SessionId` yet | Subscriber acknowledges after Operations retention; native DLQ is not poison evidence | `configured`; session ordering `not proven` |

Do not use this table to claim exactly-once delivery or subscriber processing success. For subscriber deduplication, use the received CloudEvent `(source, id)` within the subscription. The publisher sets `id` to the persisted event’s `messageId` and reuses it on redelivery. The [delivery identity example](../docs/concepts/event-envelope.md#cloudevents-integration) shows two aggregates with the same correlation and sequence and one repeated delivery.

## Per-Backend Configuration

### PostgreSQL State Store

**Config file:** `statestore-postgresql.yaml`

**Environment variables:**

| Variable                     | Description                  | Example                                                                                                               |
| ---------------------------- | ---------------------------- | --------------------------------------------------------------------------------------------------------------------- |
| `POSTGRES_CONNECTION_STRING` | PostgreSQL pgx/libpq connection string | `host=mydb.postgres.database.azure.com port=5432 user=dapr password=<secret> dbname=eventstore sslmode=require` |

### Cosmos DB State Store

**Config file:** `statestore-cosmosdb.yaml`

**Environment variables:**

| Variable              | Description               | Example                                      |
| --------------------- | ------------------------- | -------------------------------------------- |
| `COSMOSDB_URL`        | Account endpoint URL      | `https://myaccount.documents.azure.com:443/` |
| `COSMOSDB_KEY`        | Primary or secondary key  | (from Azure Portal or Key Vault)             |
| `COSMOSDB_DATABASE`   | Database name             | `eventstore`                                 |
| `COSMOSDB_COLLECTION` | Container/collection name | `actorstate`                                 |

### RabbitMQ Pub/Sub

**Config file:** `pubsub-rabbitmq.yaml`

**Environment variables:**

| Variable                     | Description            | Example                                       |
| ---------------------------- | ---------------------- | --------------------------------------------- |
| `RABBITMQ_CONNECTION_STRING` | AMQP connection string | `amqp://<username>:<password>@rabbitmq.example.com:5672/` |

### Kafka Pub/Sub

**Config file:** `pubsub-kafka.yaml`

**Environment variables:**

| Variable          | Description                      | Example                               |
| ----------------- | -------------------------------- | ------------------------------------- |
| `KAFKA_BROKERS`   | Comma-separated broker addresses | `broker1:9092,broker2:9092`           |
| `KAFKA_AUTH_TYPE` | Authentication type              | `none`, `password`, `mtls`, or `oidc` |

### Azure Service Bus Pub/Sub

**Config file:** `pubsub-servicebus.yaml`

**Environment variables:**

| Variable                       | Description                   | Example                                                                                            |
| ------------------------------ | ----------------------------- | -------------------------------------------------------------------------------------------------- |
| `SERVICEBUS_CONNECTION_STRING` | Service Bus connection string | `Endpoint=sb://mynamespace.servicebus.windows.net/;SharedAccessKeyName=dapr;SharedAccessKey=<key>` |

**Note:** Azure Service Bus does not auto-create topics. Pre-create topics matching the `{tenant}.{domain}.events` pattern before deployment.

### Access Control and Subscriber Scoping Template Variables

Some production templates use environment variable placeholders for environment-specific identity values:

- `DAPR_TRUST_DOMAIN` (used in `accesscontrol*.yaml`): SPIFFE trust domain for mTLS identity validation.
- `DAPR_NAMESPACE` (used in `accesscontrol.yaml` and `accesscontrol.sample.yaml`): Kubernetes namespace where the DAPR-enabled workloads run.
- `SUBSCRIBER_APP_ID` (used in all pub/sub configs): Authorized external subscriber app-id.
- `OPS_MONITOR_APP_ID` (used in all pub/sub configs): Operational/monitoring subscriber app-id for dead-letter topics.

Set these before applying production templates to avoid unresolved/literal placeholder values.

## Security Posture: Local vs. Production

| Aspect            | Local Dev (`AppHost/DaprComponents/`)             | Production (`deploy/dapr/`)                               |
| ----------------- | ------------------------------------------------- | --------------------------------------------------------- |
| Access Control    | `defaultAction: allow` (no mTLS)                  | `defaultAction: deny` + mTLS (SPIFFE trust domain)        |
| Component Scoping | Explicit scopes (e.g., `eventstore`)              | Explicit `scopes: ["eventstore"]` on every component      |
| Secrets           | Local Aspire dev OpenBao (non-production) / user-secrets | OpenBao (`openbao` component + `secretKeyRef` + default-deny scopes); K8s Secrets bootstrap-only (AD-24) |
| TLS               | None (local loopback)                             | mTLS via DAPR sidecar (NFR9)                              |
| Internal app channel | Development-only header admission              | Per-gateway `APP_API_TOKEN` secret and `dapr-api-token` check |
| Resiliency        | Constant retry (3 retries, 1s), shorter intervals | Exponential retry (10 retries, 15s max), longer intervals |

## Secret Management

**Never store secrets in configuration files committed to source control (NFR4, AD-24).**

Production operational and application secrets are resolved through the canonical singleton DAPR `openbao` component (`deploy/dapr/secretstore-openbao.yaml`, `secretstores.hashicorp.vault/v1`, `vaultValueType: map`, `vaultKVUsePrefix: true`, OpenBao server floor `>= 2.7.2` or `2.6.x >= 2.6.5`), governed by `deploy/dapr/openbao-secret-contract.yaml`, per-app `defaultAccess: deny` secret scopes (`openbao` and `kubernetes`), and least-privilege OpenBao HCL policies under `deploy/dapr/openbao/policies/`.

- **Kubernetes (AD-24 conforming):** Deploy `deploy/dapr/secretstore-openbao.yaml` over HTTPS (`skipVerify: "false"`) preferring a projected token file at `vaultTokenMountPath`. Dependent components (`statestore-*.yaml`, `pubsub-*.yaml`) use `auth.secretStore: openbao` and `secretKeyRef`. Kubernetes Secrets are limited to the documented bootstrap exception (`openbao-bootstrap-token`, `APP_API_TOKEN`, `DAPR_API_TOKEN`) when no projected workload-identity mount exists, plus operator-owned versioned FR37 payload KEKs (`crypto.dapr.kubernetes.secrets/v1`). Rotating the OpenBao bootstrap token requires a controlled DAPR sidecar rollout/restart (`secretstores.hashicorp.vault/v1` does not support automatic Vault-token reload); keep readiness false until initialization and `dapr-secretstore` validation pass before revoking the prior token.
- **Azure Container Apps (nonconforming for AD-24):** ACA managed DAPR and Azure Key Vault / Managed Identity guidance do **not** satisfy AD-24 until a separately approved profile proves OpenBao component support and equivalent default-deny secret-scope enforcement.
- **Docker Compose / Local Aspire (non-production):** Use Aspire secret parameters, protected temporary token files, or excluded `.env` files labeled non-production.

**Production deployment recommendation:** Use GitOps (Argo CD, Flux) or Sealed Secrets to manage DAPR component YAMLs in production. Manual `kubectl apply` of component files is acceptable for staging, but production environments should track component configuration as versioned, reviewed infrastructure-as-code. DAPR component YAMLs contain infrastructure routing — unauthorized modification redirects all events.

## Deployment Steps

### Docker Compose

1. Choose one state store config and one pub/sub config
2. Copy chosen files plus `resiliency.yaml` to a `dapr-components/` directory, and copy the sidecar-specific `accesscontrol*.yaml` files to a separate `dapr-config/` directory (see [Docker Compose Publisher](#docker-compose-publisher) for why)
3. Set required environment variables in your `.env` file
4. Add DAPR sidecar containers — see the [reference override file pattern](#docker-compose-publisher) for a complete example

### Kubernetes

1. Apply chosen component configs as DAPR component resources (including the singleton `secretstore-openbao.yaml`):

    ```bash
    kubectl apply -f secretstore-openbao.yaml
    kubectl apply -f statestore-postgresql.yaml
    kubectl apply -f pubsub-kafka.yaml
    kubectl apply -f resiliency.yaml
    kubectl apply -f accesscontrol.yaml
    kubectl apply -f accesscontrol.eventstore-admin.yaml
    kubectl apply -f accesscontrol.sample.yaml
    ```

2. Seed operational and application secrets in OpenBao under `secret/data/dapr/*` per `deploy/dapr/openbao-secret-contract.yaml`, apply the per-app HCL policies under `deploy/dapr/openbao/policies/`, and provision only bootstrap inputs (`vaultTokenMountPath` projected token or documented bootstrap Kubernetes Secret `openbao-bootstrap-token`, plus per-app `APP_API_TOKEN` and `DAPR_API_TOKEN`). Mount `APP_API_TOKEN` into the EventStore application container and configure `dapr.io/app-token-secret: "app-api-token"`. Keep the application port private to the sidecar. A configured token is required for internal authentication outside Development and does not replace sidecar mTLS or ACLs.
3. Configure DAPR annotations on your application pods with the config that matches each receiving sidecar:

    ```yaml
    annotations:
        dapr.io/enabled: "true"
        dapr.io/app-id: "eventstore"
        dapr.io/config: "accesscontrol"
        dapr.io/app-token-secret: "app-api-token"
    ```

    Use `dapr.io/config: "accesscontrol-eventstore-admin"` for the `eventstore-admin` workload and `dapr.io/config: "accesscontrol-sample"` for the `sample` workload.

### Azure Container Apps (Aspire Publisher)

1. Publish the Aspire app for Azure Container Apps and generate deployment artifacts.
2. Create/update Container Apps secrets for all required component values (for example: `POSTGRES_CONNECTION_STRING`, `SERVICEBUS_CONNECTION_STRING`, `DAPR_TRUST_DOMAIN`, `DAPR_NAMESPACE`, `SUBSCRIBER_APP_ID`, `OPS_MONITOR_APP_ID`).
3. Apply DAPR production components (`statestore-*`, `pubsub-*`, `resiliency.yaml`) to the target environment, ensuring placeholders resolve from environment/secrets.
4. Do **not** apply `accesscontrol*.yaml` in Azure Container Apps — ACA does not support DAPR `Configuration` CRDs. Use component scoping plus ACA networking isolation instead.
5. Pre-create Azure Service Bus topics/subscriptions used by your tenant/domain topology before traffic cutover.
6. Verify component load and sidecar health through Container Apps logs and DAPR health endpoint checks before promoting traffic.

## Aspire Publisher Integration

The AppHost supports three Aspire publisher targets for generating deployment manifests. Publisher environments are configured in `src/Hexalith.EventStore.AppHost/Program.cs` and selected at publish time via the `PUBLISH_TARGET` environment variable.

**Prerequisites:** Install the Aspire CLI as a global tool: `dotnet tool install -g Aspire.Cli`

The [AppHost project](../src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj) pins the Aspire SDK that defines the manifest format. Regenerate manifests with `aspire publish` when you upgrade that SDK.

### Docker Compose Publisher

**Command:**

```bash
env PUBLISH_TARGET=docker \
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

**PowerShell (Windows):**

```powershell
$env:PUBLISH_TARGET="docker"
$env:Authentication__JwtBearer__Authority=$env:OIDC_AUTHORITY
$env:Authentication__JwtBearer__Issuer=$env:OIDC_ISSUER
$env:Authentication__JwtBearer__Audience=$env:OIDC_AUDIENCE
$env:Authentication__JwtBearer__AllowedAlgorithms__0="RS256"
$env:Authentication__JwtBearer__SampleUi__GrantType="password"
$env:Authentication__JwtBearer__SampleUi__Scope=$env:OIDC_SAMPLE_SCOPE
$env:Authentication__JwtBearer__AdminUi__GrantType="client_credentials"
$env:Authentication__JwtBearer__AdminUi__Scope=$env:OIDC_ADMIN_SCOPE
Set-Item -Path 'Env:Parameters__external-sample-auth-client-id' -Value $env:OIDC_SAMPLE_CLIENT_ID
Set-Item -Path 'Env:Parameters__external-sample-auth-username' -Value $env:OIDC_SAMPLE_USERNAME
Set-Item -Path 'Env:Parameters__external-sample-auth-password' -Value $env:OIDC_SAMPLE_PASSWORD
Set-Item -Path 'Env:Parameters__external-admin-auth-client-id' -Value $env:OIDC_ADMIN_CLIENT_ID
Set-Item -Path 'Env:Parameters__external-admin-auth-client-secret' -Value $env:OIDC_ADMIN_CLIENT_SECRET
aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o .\publish-output\docker
```

**Generated output:** `docker-compose.yaml` + `.env` file containing parameterized placeholders for container images, ports, and secrets.

**Generated services include:** `eventstore`, `eventstore-admin`, `sample`, and `docker-dashboard`; additional AppHost project resources are generated too. The run-only Keycloak `security` resource is never published. Published hosts and UIs use the explicit external OIDC/client parameters above.

**DAPR sidecar handling:** `CommunityToolkit.Aspire.Hosting.Dapr` is a local dev orchestration tool. The Docker Compose publisher does **NOT** generate DAPR sidecar containers. To add DAPR support:

1. Copy production DAPR components from `deploy/dapr/` into a `dapr-components/` directory mounted as a volume. Place `accesscontrol.yaml`, `accesscontrol.eventstore-admin.yaml`, and `accesscontrol.sample.yaml` (DAPR `Configuration` resources, `kind: Configuration`) in a separate `dapr-config/` directory to avoid DAPR loading them as components.
2. Resolve environment variable placeholders in the `.env` file with production values.
3. Add sidecar containers via a `docker-compose.override.yml` file (keeps Aspire-generated `docker-compose.yaml` unchanged and reviewable):

**Reference override file pattern (`docker-compose.override.yml`):**

```yaml
services:
    eventstore-dapr:
        image: "daprio/daprd:1.18.0"
        network_mode: "service:eventstore"
        volumes:
            - ./dapr-components:/components
            - ./dapr-config:/config
        command:
            [
                "./daprd",
                "-app-id",
                "eventstore",
                "-app-port",
                "8080",
                "-components-path",
                "/components",
                "-config",
                "/config/accesscontrol.yaml",
            ]
    eventstore-admin-dapr:
        image: "daprio/daprd:1.18.0"
        network_mode: "service:eventstore-admin"
        volumes:
            - ./dapr-components:/components
            - ./dapr-config:/config
        command:
            [
                "./daprd",
                "-app-id",
                "eventstore-admin",
                "-app-port",
                "8090",
                "-components-path",
                "/components",
                "-config",
                "/config/accesscontrol.eventstore-admin.yaml",
            ]
    sample-dapr:
        image: "daprio/daprd:1.18.0"
        network_mode: "service:sample"
        volumes:
            - ./dapr-components:/components
            - ./dapr-config:/config
        command:
            [
                "./daprd",
                "-app-id",
                "sample",
                "-app-port",
                "8080",
                "-components-path",
                "/components",
                "-config",
                "/config/accesscontrol.sample.yaml",
            ]
```

Pin the DAPR sidecar image to a specific version (e.g., `1.18.0`) — avoid mutable tags like `latest` (see [CI/CD Image Tagging](#cicd-image-tagging)).

### Kubernetes Publisher

**Command:**

```bash
env PUBLISH_TARGET=k8s EnableKeycloak=false Authentication__JwtBearer__Authority="${OIDC_AUTHORITY}" Authentication__JwtBearer__Issuer="${OIDC_ISSUER}" Authentication__JwtBearer__Audience="${OIDC_AUDIENCE}" Authentication__JwtBearer__AllowedAlgorithms__0=RS256 Authentication__JwtBearer__SampleUi__GrantType=password Authentication__JwtBearer__SampleUi__Scope="${OIDC_SAMPLE_SCOPE}" Authentication__JwtBearer__AdminUi__GrantType=client_credentials Authentication__JwtBearer__AdminUi__Scope="${OIDC_ADMIN_SCOPE}" "Parameters__external-sample-auth-client-id=${OIDC_SAMPLE_CLIENT_ID}" "Parameters__external-sample-auth-username=${OIDC_SAMPLE_USERNAME}" "Parameters__external-sample-auth-password=${OIDC_SAMPLE_PASSWORD}" "Parameters__external-admin-auth-client-id=${OIDC_ADMIN_CLIENT_ID}" "Parameters__external-admin-auth-client-secret=${OIDC_ADMIN_CLIENT_SECRET}" aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o ./publish-output/k8s
```

**PowerShell (Windows):**

```powershell
$env:PUBLISH_TARGET="k8s"
$env:EnableKeycloak="false"
$env:Authentication__JwtBearer__Authority=$env:OIDC_AUTHORITY; $env:Authentication__JwtBearer__Issuer=$env:OIDC_ISSUER; $env:Authentication__JwtBearer__Audience=$env:OIDC_AUDIENCE; $env:Authentication__JwtBearer__AllowedAlgorithms__0="RS256"; $env:Authentication__JwtBearer__SampleUi__GrantType="password"; $env:Authentication__JwtBearer__SampleUi__Scope=$env:OIDC_SAMPLE_SCOPE; $env:Authentication__JwtBearer__AdminUi__GrantType="client_credentials"; $env:Authentication__JwtBearer__AdminUi__Scope=$env:OIDC_ADMIN_SCOPE
Set-Item -Path 'Env:Parameters__external-sample-auth-client-id' -Value $env:OIDC_SAMPLE_CLIENT_ID; Set-Item -Path 'Env:Parameters__external-sample-auth-username' -Value $env:OIDC_SAMPLE_USERNAME; Set-Item -Path 'Env:Parameters__external-sample-auth-password' -Value $env:OIDC_SAMPLE_PASSWORD; Set-Item -Path 'Env:Parameters__external-admin-auth-client-id' -Value $env:OIDC_ADMIN_CLIENT_ID; Set-Item -Path 'Env:Parameters__external-admin-auth-client-secret' -Value $env:OIDC_ADMIN_CLIENT_SECRET
aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o .\publish-output\k8s
```

**Note:** `EnableKeycloak=false` is required because the Kubernetes publisher does not support bind mounts (used by Keycloak's realm import). For production Kubernetes deployments, use an external OIDC provider instead of Keycloak (see [External OIDC Configuration](#external-oidc-configuration-for-production)).

**Generated output:** Helm chart with `Chart.yaml`, `values.yaml`, and templates containing Deployments, Services, and ConfigMaps for `eventstore`, `eventstore-admin`, and `sample`.

**DAPR annotation handling:** The Kubernetes publisher does **NOT** auto-generate DAPR annotations on pod templates. To add DAPR support:

1. Add DAPR annotations to each Deployment's pod template:

    ```yaml
    spec:
        template:
            metadata:
                annotations:
                    dapr.io/enabled: "true"
                    dapr.io/app-id: "eventstore"
                    dapr.io/app-port: "8080"
                    dapr.io/config: "accesscontrol"
                    dapr.io/app-token-secret: "app-api-token"
    ```

    Use `dapr.io/config: "accesscontrol-eventstore-admin"` for the `eventstore-admin` workload and `dapr.io/config: "accesscontrol-sample"` for the `sample` workload.

    **Breaking upgrade step: EventStore app-channel token.** Outside `Development`, the EventStore gateway no longer admits an internal Dapr caller from the `dapr-caller-app-id` header alone. Each caller in `Authentication:DaprInternal:AllowedCallers` must present a `dapr-api-token` header that matches the `APP_API_TOKEN` secret, and `dapr-app-channel-token` readiness is Unhealthy while callers are allow-listed and the secret is missing. The AppHost publish path does not generate this wiring, because the Kubernetes publisher emits no Dapr annotations. Add the `dapr.io/app-token-secret` annotation above to the `eventstore` pod template. Also add an `APP_API_TOKEN` environment variable to the `eventstore` container from the same Secret (`secretKeyRef` name `app-api-token`, key `token`); see `samples/deploy/kubernetes/secrets-template.yaml`. Until both are deployed, existing Staging and Production internal callers receive `401 Unauthorized`.

2. Install the DAPR operator in your Kubernetes cluster.
3. Apply production DAPR components as Kubernetes CRDs:

    ```bash
    kubectl apply -f deploy/dapr/statestore-postgresql.yaml
    kubectl apply -f deploy/dapr/pubsub-rabbitmq.yaml
    kubectl apply -f deploy/dapr/resiliency.yaml
    kubectl apply -f deploy/dapr/accesscontrol.yaml
    kubectl apply -f deploy/dapr/accesscontrol.eventstore-admin.yaml
    kubectl apply -f deploy/dapr/accesscontrol.sample.yaml
    ```

4. Create Kubernetes Secrets for connection strings referenced by environment variables.

### Azure Container Apps Publisher

**Command:**

```bash
env PUBLISH_TARGET=aca EnableKeycloak=false Authentication__JwtBearer__Authority="${OIDC_AUTHORITY}" Authentication__JwtBearer__Issuer="${OIDC_ISSUER}" Authentication__JwtBearer__Audience="${OIDC_AUDIENCE}" Authentication__JwtBearer__AllowedAlgorithms__0=RS256 Authentication__JwtBearer__SampleUi__GrantType=password Authentication__JwtBearer__SampleUi__Scope="${OIDC_SAMPLE_SCOPE}" Authentication__JwtBearer__AdminUi__GrantType=client_credentials Authentication__JwtBearer__AdminUi__Scope="${OIDC_ADMIN_SCOPE}" "Parameters__external-sample-auth-client-id=${OIDC_SAMPLE_CLIENT_ID}" "Parameters__external-sample-auth-username=${OIDC_SAMPLE_USERNAME}" "Parameters__external-sample-auth-password=${OIDC_SAMPLE_PASSWORD}" "Parameters__external-admin-auth-client-id=${OIDC_ADMIN_CLIENT_ID}" "Parameters__external-admin-auth-client-secret=${OIDC_ADMIN_CLIENT_SECRET}" aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o ./publish-output/azure
```

**PowerShell (Windows):**

```powershell
$env:PUBLISH_TARGET="aca"
$env:EnableKeycloak="false"
$env:Authentication__JwtBearer__Authority=$env:OIDC_AUTHORITY; $env:Authentication__JwtBearer__Issuer=$env:OIDC_ISSUER; $env:Authentication__JwtBearer__Audience=$env:OIDC_AUDIENCE; $env:Authentication__JwtBearer__AllowedAlgorithms__0="RS256"; $env:Authentication__JwtBearer__SampleUi__GrantType="password"; $env:Authentication__JwtBearer__SampleUi__Scope=$env:OIDC_SAMPLE_SCOPE; $env:Authentication__JwtBearer__AdminUi__GrantType="client_credentials"; $env:Authentication__JwtBearer__AdminUi__Scope=$env:OIDC_ADMIN_SCOPE
Set-Item -Path 'Env:Parameters__external-sample-auth-client-id' -Value $env:OIDC_SAMPLE_CLIENT_ID; Set-Item -Path 'Env:Parameters__external-sample-auth-username' -Value $env:OIDC_SAMPLE_USERNAME; Set-Item -Path 'Env:Parameters__external-sample-auth-password' -Value $env:OIDC_SAMPLE_PASSWORD; Set-Item -Path 'Env:Parameters__external-admin-auth-client-id' -Value $env:OIDC_ADMIN_CLIENT_ID; Set-Item -Path 'Env:Parameters__external-admin-auth-client-secret' -Value $env:OIDC_ADMIN_CLIENT_SECRET
aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o .\publish-output\azure
```

**Note:** `EnableKeycloak=false` is recommended for production ACA deployments. Use an external OIDC provider.

**Generated output:** Bicep modules including: `main.bicep` (subscription-scoped orchestrator), ACR module (Azure Container Registry), Container Apps Environment module, and per-service modules (`eventstore.bicep`, `sample.bicep`) with managed identity.

**DAPR configuration handling:** The Bicep output does **NOT** include DAPR configuration. Azure Container Apps has native DAPR support that must be configured separately:

1. Enable DAPR in the Container Apps Environment via Bicep or Azure Portal.
2. Configure each container app with DAPR settings (app-id, app-port).
3. Create DAPR components in the Container Apps Environment for state store and pub/sub, referencing the production configs from `deploy/dapr/`.
4. Use managed identity for secret references where possible.

### External OIDC Configuration for Production

Publisher manifests contain no local Keycloak credentials. Configure the same external OIDC contract on the `eventstore`, `eventstore-admin`, and `sample-api` containers:

| Variable                                          | Description                 | Example                                           |
| ------------------------------------------------- | --------------------------- | ------------------------------------------------- |
| `Authentication__JwtBearer__Authority`            | OIDC discovery URL (issuer) | `https://login.microsoftonline.com/{tenant}/v2.0` |
| `Authentication__JwtBearer__Issuer`               | Expected token issuer       | `https://login.microsoftonline.com/{tenant}/v2.0` |
| `Authentication__JwtBearer__Audience`             | Primary accepted token audience; optional when `ValidAudiences` is populated | `api://hexalith-eventstore` |
| `Authentication__JwtBearer__ValidAudiences__0`    | Alternative or additional accepted audience | `api://hexalith-eventstore`             |
| `Authentication__JwtBearer__AllowedAlgorithms__0` | Allowed asymmetric algorithm | `RS256`                                          |
| `Authentication__JwtBearer__RequireHttpsMetadata` | Require HTTPS for metadata  | `true` (recommended for production)               |
| `Authentication__JwtBearer__AllowInsecureSymmetricKey` | Legacy non-Production symmetric-mode exception | `false` (Production always rejects symmetric mode) |

Production startup requires exactly one authentication mode and only OIDC is permitted: set an absolute HTTPS `Authority`, keep `RequireHttpsMetadata=true`, set no `SigningKey`, and provide a non-blank issuer plus at least one audience. Both missing and dual-mode configuration fail before the host serves. Accepted signing algorithms are explicitly restricted to asymmetric RSA/PSS/ECDSA algorithms.

## CI/CD Image Tagging

The `deploy-staging.yml` workflow uses `staging-latest` mutable tags for staging deployments. For production, use immutable tags — either a SemVer tag (e.g., `v1.2.3`) or a SHA digest (e.g., `@sha256:abc123...`). Mutable tags like `latest` or `staging-latest` mean rollbacks may silently pick up a different image than the one originally deployed.

## Validating Configuration

After deployment, verify the configuration:

1. **DAPR sidecar health:** `GET http://localhost:3500/v1.0/healthz` returns 200
2. **Component loaded:** Check DAPR sidecar logs for `component loaded. name: statestore` and `component loaded. name: pubsub`
3. **Actor state store:** Verify actor activation succeeds by sending a test command
4. **Pub/sub delivery:** Verify events publish and subscribers receive them
5. **Subscriber failure:** Simulate a subscriber failure and confirm the delivery stays retryable until the subscriber handles it or Operations confirms a scoped poison record
6. **Access control:** Verify unauthorized app-ids receive 403 Forbidden from DAPR sidecar

## Adding New Domain Services

When adding a new domain service to the production deployment:

1. **Do NOT** add it to state store scopes -- domain services have zero state store access (D4)
2. **Do NOT** add it to pub/sub component scopes -- domain services have zero pub/sub access (D4)
3. Create a dedicated `accesscontrol.<service>.yaml` for the new receiving sidecar, using `accesscontrol.sample.yaml` as the template
4. Bind that config only to the new workload via its DAPR config setting or annotation
5. If the domain service needs to receive invocations from eventstore, ensure its `defaultAction: deny` policy allows only the specific operations needed
6. Update subscription files if the domain service processes events from specific topics

## Adding New Subscriber Services

When adding a new external event subscriber:

1. Add the subscriber app-id to pub/sub `scopes` list
2. Add topic authorization to `subscriptionScopes` metadata
3. Deny publishing via `publishingScopes` metadata (subscribers should never publish)
4. Create a declarative subscription YAML (see `subscription-sample-counter.yaml` as template)
5. Update access control if the subscriber needs to invoke other services

See inline documentation in each pub/sub config file for detailed step-by-step instructions.

## Adding a New Backend

The NFR29 portability guarantee means any DAPR-compatible backend works — not just the pre-built configs in `deploy/dapr/`. To add a new backend (e.g., Azure Table Storage, DynamoDB, NATS):

### State Store

1. Find the DAPR component spec for your backend at [DAPR State Store Components](https://docs.dapr.io/reference/components-reference/supported-state-stores/)
2. Create a new YAML file in `deploy/dapr/` following the pattern in `statestore-postgresql.yaml`
3. Required metadata fields:
    - `actorStateStore: "true"` (required for DAPR actors)
    - Connection credentials via `{env:VAR_NAME}` references (never hardcode)
4. The component `metadata.name` **must** be `statestore` (matches what the application code references)
5. Add `scopes: ["eventstore"]` (D4 requirement — only eventstore accesses the state store)
6. Verify the backend supports ETag-based optimistic concurrency (D1 hard requirement)

### Pub/Sub

1. Find the DAPR component spec at [DAPR Pub/Sub Components](https://docs.dapr.io/reference/components-reference/supported-pubsub/)
2. Create a new YAML file following the pattern in `pubsub-rabbitmq.yaml`
3. Required metadata fields:
    - Do not configure broker message expiry, overflow limits or a component dead-letter route that can remove a delivery before the subscriber handles it or Operations confirms capture
    - `publishingScopes` and `subscriptionScopes` (copy from existing pub/sub configs)
    - Connection credentials via `{env:VAR_NAME}` references
4. The component `metadata.name` **must** be `pubsub` (matches what the application code references)
5. Add `scopes` list: `["eventstore", "{env:SUBSCRIBER_APP_ID}", "{env:OPS_MONITOR_APP_ID}"]` — must include `eventstore` (publisher) plus any authorized subscriber app-ids
6. Verify the backend supports CloudEvents 1.0 and at-least-once delivery
 <!-- End of deployment README -->
