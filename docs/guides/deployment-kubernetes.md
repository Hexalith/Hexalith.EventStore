[← Back to Hexalith.EventStore](../../README.md)

# Kubernetes Deployment Guide

Deploy the Hexalith.EventStore sample application to a Kubernetes cluster with DAPR operator-managed sidecars and Helm chart manifests. This guide uses the .NET Aspire Kubernetes publisher to generate Helm charts, then adds DAPR annotations, CRD-based components, the OpenBao-backed DAPR secret store (`deploy/dapr/secretstore-openbao.yaml`), and bootstrap-only Kubernetes Secrets for a conforming AD-24 deployment. It is intended for operators and developers who have completed the [Docker Compose Deployment Guide](deployment-docker-compose.md) and want to run the system in a Kubernetes environment.

> **Prerequisites:** [Prerequisites](../getting-started/prerequisites.md) — .NET 11 SDK, DAPR CLI, Aspire CLI, plus Kubernetes-specific tools listed below

## What You Already Know

If you followed the [Docker Compose Deployment Guide](deployment-docker-compose.md), you already understand:

- **Aspire publisher workflow** — generating deployment manifests from the AppHost topology definition
- **DAPR building blocks** — state store, pub/sub, service invocation, and actor placement
- **Health endpoints** — `/health`, `/alive`, and `/ready` for verifying system readiness
- **Backend swap** — changing state store or pub/sub by swapping DAPR component YAML files with zero code changes
- **Domain service isolation** — domain services have zero infrastructure access (D4)

**What's new in Kubernetes:**

| Concept                 | Docker Compose                                        | Kubernetes                                                                                               |
| ----------------------- | ----------------------------------------------------- | -------------------------------------------------------------------------------------------------------- |
| DAPR sidecar injection  | Manual container definitions in `docker-compose.yaml` | Automatic via `dapr.io/enabled: "true"` annotation — the DAPR operator injects the sidecar container     |
| Component configuration | File-mounted YAML volumes                             | Kubernetes CRDs (`kubectl apply -f`) — the DAPR operator watches for Component resources                 |
| Secret management       | `.env` file (excluded from source control)            | OpenBao via DAPR `openbao` component (`secretKeyRef` + default-deny scopes); K8s Secrets bootstrap-only |
| Networking              | Docker Compose network (`service:` DNS)               | Kubernetes Service DNS (`<service>.<namespace>.svc.cluster.local`)                                       |
| Authentication          | Keycloak container (local OIDC)                       | External OIDC provider (required — K8s publisher does not support bind mounts for Keycloak realm import) |
| Scaling                 | Manual `replicas:` in compose                         | Horizontal Pod Autoscaler (HPA) / KEDA                                                                   |
| Health checks           | Docker `HEALTHCHECK` directive                        | Kubernetes `livenessProbe`, `readinessProbe`, `startupProbe`                                             |
| Manifest source         | `aspire publish` → `docker-compose.yaml`              | `aspire publish` → Helm chart (`Chart.yaml`, `values.yaml`, templates)                                   |
| Service identity        | Docker network isolation                              | SPIFFE-based mTLS via DAPR Sentry (certificate-based service identity)                                   |

## What You'll Deploy

The Kubernetes deployment includes the Command API Gateway, the Counter sample domain service, DAPR sidecars auto-injected by the DAPR operator, external state store and pub/sub backends, and an external OIDC provider for authentication.

```mermaid
flowchart TB
    Client([HTTP Client])
    OIDC([External OIDC Provider<br/>Entra ID / Okta / Auth0])

    subgraph K8sCluster["Kubernetes Cluster"]
        subgraph DaprSystem["dapr-system namespace"]
            Operator[DAPR Operator]
            Injector[Sidecar Injector]
            Placement[Placement Service]
            Sentry[Sentry<br/>mTLS CA]
        end

        subgraph HexalithNS["hexalith namespace"]
            subgraph CmdPod["eventstore Pod (2/2)"]
                EventStore[Command API Gateway<br/>:8080]
                CmdSidecar(DAPR Sidecar<br/>app-id: eventstore)
            end

            subgraph SamplePod["sample Pod (2/2)"]
                Sample[Domain Service<br/>Counter Sample]
                SampleSidecar(DAPR Sidecar<br/>app-id: sample)
            end

            CmdSidecar -->|Service Invocation| SampleSidecar
        end

        StateStore[(External State Store<br/>PostgreSQL / Cosmos DB)]
        PubSub[(External Pub/Sub<br/>RabbitMQ / Kafka / Service Bus)]
    end

    Client -->|REST + JWT| EventStore
    Client -.->|Token Request| OIDC
    CmdSidecar -->|State Store API| StateStore
    CmdSidecar -->|Pub/Sub API| PubSub
    Placement -->|Actor Assignment| CmdSidecar
    Sentry -->|mTLS Certificates| CmdSidecar
    Sentry -->|mTLS Certificates| SampleSidecar
    Operator -->|Sidecar Injection| CmdPod
    Operator -->|Sidecar Injection| SamplePod
```

<details>
<summary>Deployment topology text description</summary>

The diagram shows the Kubernetes deployment topology for Hexalith.EventStore.

An HTTP Client obtains JWT tokens from an External OIDC Provider (such as Microsoft Entra ID, Okta, or Auth0) and sends authenticated REST requests to the Command API Gateway.

The Kubernetes cluster contains two namespaces:

1. **dapr-system namespace**: Contains four DAPR system pods:
    - **DAPR Operator** — watches for DAPR-annotated pods and manages component CRDs
    - **Sidecar Injector** — injects DAPR sidecar containers into annotated pods
    - **Placement Service** — manages actor assignment, ensuring each aggregate identity is processed by exactly one actor instance
    - **Sentry** — issues and rotates mTLS certificates for service-to-service communication

2. **hexalith namespace**: Contains two application pods:
    - **eventstore Pod** (shows 2/2 containers — app + DAPR sidecar): The Command API Gateway listens on port 8080. Its DAPR sidecar (app-id: eventstore) handles all infrastructure interactions: persisting events and actor state to the external state store, publishing domain events via pub/sub, and invoking the sample domain service through DAPR service invocation.
    - **sample Pod** (shows 2/2 containers — app + DAPR sidecar): The Counter Sample domain service runs with its own DAPR sidecar (app-id: sample). The sample sidecar receives service invocation calls from the eventstore sidecar. The sample domain service has zero infrastructure access — it cannot read or write to the state store or pub/sub (D4).

The external state store (PostgreSQL or Azure Cosmos DB) and external pub/sub (RabbitMQ, Kafka, or Azure Service Bus) run outside the cluster or as separate managed services. DAPR Sentry provides mTLS certificates to both application sidecars for encrypted service-to-service communication.

</details>

## Prerequisites

Before starting, ensure you have the following installed:

- **kubectl** — Kubernetes CLI (`kubectl version --client` to check)
- **Helm 3** — Kubernetes package manager (`helm version` to check)
- **Kubernetes cluster** — one of:
    - **minikube** (local development)
    - **kind** (Kubernetes in Docker)
    - **AKS** (Azure Kubernetes Service)
    - **EKS** (Amazon Elastic Kubernetes Service)
    - **GKE** (Google Kubernetes Engine)
- **.NET 11 SDK** — version 11.0.100 or later patch in the same feature band, including the .NET 11 ASP.NET Core runtime (`dotnet --version` to check)
- **Aspire CLI** — install as a global tool if not already present:

    ```bash
    dotnet tool install -g Aspire.Cli
    ```

- **DAPR CLI** — version 1.14 or later (`dapr --version` to check)
- **Container registry access** — a registry your cluster can pull from (Docker Hub, ACR, ECR, GCR, or a local alternative)

### Quick Start Cluster

For local development, create a minikube cluster with sufficient resources:

```bash
minikube start --cpus=4 --memory=8192 --driver=docker
```

> **Minimum cluster requirements:** 2 nodes (or a single node with equivalent resources), 4 GB RAM each. The cluster needs capacity for eventstore + sample + DAPR system pods + state store + pub/sub backends.

## Install DAPR on Kubernetes

Install the DAPR control plane into your Kubernetes cluster. Pin the DAPR runtime version to match the SDK version used by the application.

> **Note:** The project obtains its DAPR SDK pin from `references/Hexalith.Builds/Props/Directory.Packages.props` (the shared source of truth; the root `Directory.Packages.props` only imports it). Use a compatible DAPR runtime version. Consult the [DAPR SDK-to-runtime compatibility matrix](https://docs.dapr.io/operations/support/support-release-policy/) for version mapping.

Install DAPR with a pinned runtime version for staging/development-only local clusters. For production clusters, override every DAPR control-plane and sidecar image (`daprd`, `operator`, `injector`, `sentry`, `placement`, `scheduler`) with its immutable `@sha256:` multi-arch digest from `deploy/immutable-image-matrix.yaml` (`deploy/dapr/qualification/runtime-lock-1.19.3.json`) — version-looking tags alone are not immutable production authority:

```bash
# Staging/development-only quick install (production must pin @sha256: digests in Helm values)
dapr init -k --runtime-version 1.19.3
```

> **Alternative (staging/development-only chart install; add immutable `@sha256:` image overrides for production):**
>
> ```bash
> # Staging/development-only chart install without production digest overrides
> helm repo add dapr https://dapr.github.io/helm-charts/
> helm repo update
> helm install dapr dapr/dapr --namespace dapr-system --create-namespace --version 1.19.3
> ```

Verify the installation — all four DAPR system pods should be Running:

```bash
dapr status -k
```

Expected output shows four components running:

| NAME                  | NAMESPACE   | STATUS  |
| --------------------- | ----------- | ------- |
| dapr-operator         | dapr-system | Running |
| dapr-sidecar-injector | dapr-system | Running |
| dapr-placement-server | dapr-system | Running |
| dapr-sentry           | dapr-system | Running |

Verify DAPR CRDs are installed:

```bash
kubectl get crd | grep dapr
```

> **PowerShell (Windows):**
>
> ```powershell
> kubectl get crd | Select-String dapr
> ```

Expected CRDs:

- `components.dapr.io`
- `configurations.dapr.io`
- `resiliencies.dapr.io`
- `subscriptions.dapr.io`

## Generate Kubernetes Manifests

The Aspire AppHost includes a Kubernetes publisher that generates a Helm chart from the Aspire topology definition.

```bash
env PUBLISH_TARGET=k8s EnableKeycloak=false Authentication__JwtBearer__Authority="${OIDC_AUTHORITY}" Authentication__JwtBearer__Issuer="${OIDC_ISSUER}" Authentication__JwtBearer__Audience="${OIDC_AUDIENCE}" Authentication__JwtBearer__AllowedAlgorithms__0=RS256 Authentication__JwtBearer__SampleUi__GrantType=password Authentication__JwtBearer__SampleUi__Scope="${OIDC_SCOPE}" Authentication__JwtBearer__AdminUi__GrantType=password Authentication__JwtBearer__AdminUi__Scope="${OIDC_SCOPE}" "Parameters__external-sample-auth-client-id=${OIDC_SAMPLE_CLIENT_ID}" "Parameters__external-sample-auth-username=${OIDC_SAMPLE_USERNAME}" "Parameters__external-sample-auth-password=${OIDC_SAMPLE_PASSWORD}" "Parameters__external-admin-auth-client-id=${OIDC_ADMIN_CLIENT_ID}" "Parameters__external-admin-auth-username=${OIDC_ADMIN_USERNAME}" "Parameters__external-admin-auth-password=${OIDC_ADMIN_PASSWORD}" aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o ./publish-output/k8s
```

> **PowerShell (Windows):**
>
> ```powershell
> $env:PUBLISH_TARGET='k8s'; $env:EnableKeycloak='false'; $env:Authentication__JwtBearer__Authority=$env:OIDC_AUTHORITY; $env:Authentication__JwtBearer__Issuer=$env:OIDC_ISSUER; $env:Authentication__JwtBearer__Audience=$env:OIDC_AUDIENCE; $env:Authentication__JwtBearer__AllowedAlgorithms__0='RS256'; $env:Authentication__JwtBearer__SampleUi__GrantType='password'; $env:Authentication__JwtBearer__SampleUi__Scope=$env:OIDC_SCOPE; $env:Authentication__JwtBearer__AdminUi__GrantType='password'; $env:Authentication__JwtBearer__AdminUi__Scope=$env:OIDC_SCOPE; Set-Item -Path 'Env:Parameters__external-sample-auth-client-id' -Value $env:OIDC_SAMPLE_CLIENT_ID; Set-Item -Path 'Env:Parameters__external-sample-auth-username' -Value $env:OIDC_SAMPLE_USERNAME; Set-Item -Path 'Env:Parameters__external-sample-auth-password' -Value $env:OIDC_SAMPLE_PASSWORD; Set-Item -Path 'Env:Parameters__external-admin-auth-client-id' -Value $env:OIDC_ADMIN_CLIENT_ID; Set-Item -Path 'Env:Parameters__external-admin-auth-username' -Value $env:OIDC_ADMIN_USERNAME; Set-Item -Path 'Env:Parameters__external-admin-auth-password' -Value $env:OIDC_ADMIN_PASSWORD; aspire publish --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj -o ./publish-output/k8s
> ```

**Important:** `EnableKeycloak=false` is **required**. The Kubernetes publisher does not support bind mounts used by Keycloak's realm import. Production Kubernetes deployments must use an external OIDC provider.

The Aspire Kubernetes publisher (`Aspire.Hosting.Kubernetes` 17.0.0) is stable. Inspect the generated Helm chart before deploying.

### Expected Generated Structure

The publisher generates a Helm chart with this structure:

```text
publish-output/k8s/
  Chart.yaml                  # Helm chart metadata
  values.yaml                 # Parameterized values (image digests, replica counts, resource limits)
  templates/
    eventstore.yaml           # Deployment + Service for Command API Gateway
    sample.yaml               # Deployment + Service for Counter Sample
```

### Customize Key Parameters

Aspire's default Kubernetes `values.yaml` emits `:latest` placeholders and includes `k8s-dashboard` plus demonstration/unreleased workloads (`eventstore-admin`, `eventstore-admin-ui`, `sample*`). Before rendering production manifests, replace `parameters.eventstore.eventstore_image` with the exact immutable OCI image-index digest recorded by the canonical `ReleaseIdentity`, strip non-production workloads, and run `python3 deploy/images.py check k8s-values` and `apply k8s` / `check k8s` (see [Pin immutable production container images](../operations/immutable-production-images.md)):

```yaml
# Production values.yaml: immutable OCI image-index digest from validated ReleaseIdentity
parameters:
    eventstore:
        port_http: 8080
        eventstore_image: "registry.hexalith.com/eventstore@sha256:<validated-release-identity-index-digest>"
```

Never deploy `latest`, `staging-latest`, SemVer-only tags, Git-SHA-only tags, single-platform child digests, image config digests, or permanently rejected `v3.94.1` to production. Pin DAPR control-plane and sidecar images (`daprd`, `operator`, `injector`, `sentry`, `placement`, `scheduler`) to their reviewed multi-arch digests in `deploy/immutable-image-matrix.yaml` (sourced from `deploy/dapr/qualification/runtime-lock-1.19.3.json`).

> **Note:** Exact field names depend on the Aspire SDK pinned in the [AppHost project](../../src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj). Always inspect the generated `values.yaml` before modifying.

## Container Image Provenance and Staging/Development-Only Local Builds

Production Kubernetes clusters must pull **only** pre-published `registry.hexalith.com/eventstore@sha256:<64 lowercase hex>` OCI image-index digests verified against a canonical `ReleaseIdentity` (`python3 deploy/images.py verify-provenance`). After rollout, inspect `status.containerStatuses[].imageID` with `python3 deploy/images.py verify-runtime` to confirm every pod runs the approved index or recorded platform child digest. For rollback, deploy a previously validated immutable digest with verified schema/downgrade evidence via `python3 deploy/images.py rollback` — never retag or re-resolve a historical release tag.

### Build Container Images (Staging/Development-Only)

Use the .NET SDK container publishing feature (no Dockerfile required) **for local development and staging testing only** — local tag builds never authorize production deployment:

```bash
# Staging/development-only local container builds (never production)
SOURCE_SHA="$(git rev-parse HEAD)"
RELEASE_VERSION=0.0.0-local.1
CREATED="$(date -u '+%Y-%m-%dT%H:%M:%SZ')"
SOURCE_URL="https://github.com/Hexalith/Hexalith.EventStore/commit/$SOURCE_SHA"
dotnet publish src/Hexalith.EventStore/Hexalith.EventStore.csproj --os linux --arch x64 -t:PublishContainer -p:ContainerRegistry= -p:ContainerRepository=hexalith-eventstore -p:ContainerImageTag="$RELEASE_VERSION" -p:ContainerProvenanceSourceSha="$SOURCE_SHA" -p:ContainerProvenanceReleaseVersion="$RELEASE_VERSION" -p:ContainerProvenanceCreated="$CREATED" -p:ContainerProvenanceReleaseUrl="$SOURCE_URL"
dotnet publish samples/Hexalith.EventStore.Sample/Hexalith.EventStore.Sample.csproj --os linux --arch x64 -t:PublishContainer -p:ContainerRegistry= -p:ContainerRepository=hexalith-sample -p:ContainerImageTag="$RELEASE_VERSION" -p:ContainerProvenanceSourceSha="$SOURCE_SHA" -p:ContainerProvenanceReleaseVersion="$RELEASE_VERSION" -p:ContainerProvenanceCreated="$CREATED" -p:ContainerProvenanceReleaseUrl="$SOURCE_URL"
```

`ContainerProvenanceSourceSha`, `ContainerProvenanceReleaseVersion`, and
`ContainerProvenanceCreated` are mandatory; they bind the image labels to the exact source,
published tag, and one shared creation instant.

### Push to a Staging/Development Registry (Non-Production)

Tag and push to a non-production staging registry **for staging/development testing only** (production promotion uses the central release-published OCI image-index digest, never manual tag pushes):

```bash
# Staging/development-only registry push (never production)
RELEASE_VERSION=0.0.0-local.1
docker tag "hexalith-eventstore:$RELEASE_VERSION" "myregistry.azurecr.io/hexalith-eventstore:$RELEASE_VERSION"
docker push "myregistry.azurecr.io/hexalith-eventstore:$RELEASE_VERSION"

docker tag "hexalith-sample:$RELEASE_VERSION" "myregistry.azurecr.io/hexalith-sample:$RELEASE_VERSION"
docker push "myregistry.azurecr.io/hexalith-sample:$RELEASE_VERSION"
```

### Local Cluster Alternatives (Staging/Development-Only)

For local development clusters that don't pull from external registries:

```bash
# Staging/development-only local cluster load
RELEASE_VERSION=0.0.0-local.1
# minikube
minikube image load "hexalith-eventstore:$RELEASE_VERSION"
minikube image load "hexalith-sample:$RELEASE_VERSION"

# kind
kind load docker-image "hexalith-eventstore:$RELEASE_VERSION"
kind load docker-image "hexalith-sample:$RELEASE_VERSION"
```

Update staging `values.yaml` with the loaded image reference for local clusters, or use the validated `@sha256:` OCI index digest for production clusters.

## Add DAPR Annotations and Kubernetes Probes

Use the [workload probe matrix and renderer](../operations/health-probes.md) to
apply and verify health settings across the complete publish graph before promotion.
The examples below show only part of the graph.

The Kubernetes publisher does **not** auto-generate DAPR annotations or Kubernetes health probes. You must add these manually to each Deployment's pod template spec in the generated Helm chart templates.

### eventstore Deployment

Add the following to `templates/eventstore.yaml` at `spec.template.metadata.annotations` and `spec.template.spec.containers`:

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
    name: eventstore
spec:
    template:
        metadata:
            annotations:
                # --- DAPR annotations (add these) ---
                dapr.io/enabled: "true"
                dapr.io/app-id: "eventstore"
                dapr.io/app-port: "8080"
                dapr.io/app-protocol: "http"
                dapr.io/enable-app-health-check: "true"
                dapr.io/app-health-check-path: "/alive"
                dapr.io/app-health-probe-interval: "5"
                dapr.io/app-health-probe-timeout: "500"
                dapr.io/app-health-threshold: "3"
                dapr.io/config: "accesscontrol"
                # Sidecar sends this secret's token to the app as dapr-api-token.
                dapr.io/app-token-secret: "app-api-token"
                dapr.io/sidecar-cpu-request: "100m"
                dapr.io/sidecar-memory-request: "128Mi"
                dapr.io/sidecar-cpu-limit: "300m"
                dapr.io/sidecar-memory-limit: "256Mi"
        spec:
            containers:
                - name: eventstore
                  # ... (existing image, ports from generated template)
                  env:
                      # Append this item to the generated env list; do not add a second env key.
                      # The app compares dapr-api-token with this same secret.
                      - name: APP_API_TOKEN
                        valueFrom:
                            secretKeyRef:
                                name: app-api-token
                                key: token
                  resources:
                      requests:
                          cpu: "250m"
                          memory: "256Mi"
                      limits:
                          cpu: "1000m"
                          memory: "512Mi"
                  # --- Kubernetes probes (add these) ---
                  startupProbe:
                      httpGet:
                          path: /alive
                          port: 8080
                      failureThreshold: 30
                      periodSeconds: 2
                  livenessProbe:
                      httpGet:
                          path: /alive
                          port: 8080
                  readinessProbe:
                      timeoutSeconds: 5
                      httpGet:
                          path: /ready
                          port: 8080
```

> **AD-24 Secret Custody & Bootstrap Token Rotation:** Production operational and application secrets are stored in OpenBao (`>= 2.7.2` or `2.6.x >= 2.6.5`) and resolved through the singleton DAPR component `openbao` (`deploy/dapr/secretstore-openbao.yaml`, `secretstores.hashicorp.vault/v1`, `vaultValueType: map`, `vaultKVUsePrefix: true`, HTTPS with `skipVerify: "false"`, `vaultTokenMountPath`). Dependent components use `auth.secretStore: openbao` and `secretKeyRef`, and every per-app DAPR `Configuration` enforces `defaultAccess: deny` for both `openbao` and `kubernetes` secret stores. Kubernetes Secrets are limited to documented bootstrap inputs (`openbao-bootstrap-token`, `APP_API_TOKEN`, `DAPR_API_TOKEN`) when no projected workload-identity mount is available, plus operator-owned FR37 payload KEKs (`crypto.dapr.kubernetes.secrets/v1`). Because `secretstores.hashicorp.vault/v1` does **not** automatically reload rotated Vault tokens, rotating the OpenBao bootstrap token requires a controlled DAPR sidecar rollout/restart while keeping readiness false until component initialization and declared secret validation succeed, followed by revoking the prior token.
>
> **Breaking upgrade step: internal app-channel token.** Outside `Development`, EventStore no longer admits an internal Dapr caller from the `dapr-caller-app-id` header alone. A caller listed in `Authentication:DaprInternal:AllowedCallers` must also present a `dapr-api-token` header that matches the gateway's `APP_API_TOKEN` secret. While callers are allow-listed and `APP_API_TOKEN` is missing, the `dapr-app-channel-token` readiness check (tag `ready`) reports Unhealthy. Before you upgrade Staging or Production, create the `app-api-token` Kubernetes Secret with a random `token` value. Add the `dapr.io/app-token-secret` annotation and the `APP_API_TOKEN` environment variable shown above. Until both are deployed, existing internal callers receive `401 Unauthorized`. The token authenticates only the sidecar-to-app channel; mTLS and deny-by-default access control remain required. See `samples/deploy/kubernetes/dapr-annotations-example.yaml` and `samples/deploy/kubernetes/secrets-template.yaml`.

### sample Deployment

Add the following to `templates/sample.yaml`:

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
    name: sample
spec:
    template:
        metadata:
            annotations:
                # --- DAPR annotations (add these) ---
                dapr.io/enabled: "true"
                dapr.io/app-id: "sample"
                dapr.io/app-port: "8080"
                dapr.io/app-protocol: "http"
                dapr.io/enable-app-health-check: "true"
                dapr.io/app-health-check-path: "/alive"
                dapr.io/app-health-probe-interval: "5"
                dapr.io/app-health-probe-timeout: "500"
                dapr.io/app-health-threshold: "3"
                dapr.io/config: "accesscontrol-sample"
                dapr.io/app-token-secret: "sample-app-api-token"
                dapr.io/sidecar-cpu-request: "100m"
                dapr.io/sidecar-memory-request: "128Mi"
                dapr.io/sidecar-cpu-limit: "300m"
                dapr.io/sidecar-memory-limit: "256Mi"
        spec:
            containers:
                - name: sample
                  # Preserve image, ports and other generated environment entries.
                  env:
                      - name: APP_API_TOKEN
                        valueFrom:
                            secretKeyRef:
                                name: sample-app-api-token
                                key: token
                  resources:
                      requests:
                          cpu: "100m"
                          memory: "128Mi"
                      limits:
                          cpu: "500m"
                          memory: "256Mi"
                  startupProbe:
                      httpGet:
                          path: /alive
                          port: 8080
                      failureThreshold: 30
                      periodSeconds: 2
                  livenessProbe:
                      httpGet:
                          path: /alive
                          port: 8080
                  readinessProbe:
                      timeoutSeconds: 5
                      httpGet:
                          path: /ready
                          port: 8080
```

> **Why `startupProbe` with `failureThreshold: 30`?** DAPR sidecar initialization (connecting to placement service, loading components, establishing mTLS) can take 10–30 seconds on cold starts. Without a startup probe, the liveness probe may kill the pod before the sidecar is ready.

## Apply DAPR Components

DAPR components in Kubernetes are applied as Custom Resource Definitions (CRDs), unlike Docker Compose where they are file-mounted. Use the component examples in `deploy/dapr/` as inputs. Before applying them, scope the actor store `statestore` to `eventstore` only. Provision a distinct non-actor `operational-statestore` for `eventstore` and `eventstore-admin` with shared keys, separate storage and OpenBao-backed credentials. The example actor store alone cannot satisfy the published hosts. Confirm the Dapr injector supplies `DAPR_HTTP_PORT` to every application.

### Create the Target Namespace

```bash
kubectl create namespace hexalith
```

### Select and Apply Components

Choose **one** state store and **one** pub/sub backend, then apply the required infrastructure components:

**State store** — pick one:

```bash
# PostgreSQL (recommended for production)
kubectl apply -f deploy/dapr/statestore-postgresql.yaml -n hexalith

# OR Azure Cosmos DB
kubectl apply -f deploy/dapr/statestore-cosmosdb.yaml -n hexalith
```

**Pub/sub** — pick one:

```bash
# RabbitMQ
kubectl apply -f deploy/dapr/pubsub-rabbitmq.yaml -n hexalith

# OR Kafka
kubectl apply -f deploy/dapr/pubsub-kafka.yaml -n hexalith

# OR Azure Service Bus
kubectl apply -f deploy/dapr/pubsub-servicebus.yaml -n hexalith
```

**Always apply** these components:

```bash
kubectl apply -f deploy/dapr/resiliency.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.eventstore-admin.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.sample.yaml -n hexalith
kubectl apply -f deploy/dapr/subscription-sample-counter.yaml -n hexalith
```

> **Important:** The `subscription-sample-counter.yaml` uses DAPR Subscriptions API v2alpha1, which requires DAPR 1.12+.

### Component Scoping

The production DAPR component files already include `scopes: [eventstore]` on state store, pub/sub, and config store CRDs. This restricts access to eventstore only — domain services have zero infrastructure access (D4).

> **Warning:** `DAPR_TRUST_DOMAIN` and `DAPR_NAMESPACE` in the `accesscontrol*.yaml` files **must** be explicitly set. The fallback defaults (`hexalith.io` and `hexalith`) are reference values only — `hexalith.io` is a real domain and not safe for production use without intentional configuration. See [Configure OpenBao Secret Store and Bootstrap Inputs (AD-24)](#configure-openbao-secret-store-and-bootstrap-inputs-ad-24) for secret custody and overlay variables.

## Configure OpenBao Secret Store and Bootstrap Inputs (AD-24)

**Critical:** Production operational and application credentials must **never** use `{env:VAR}` placeholders or general-purpose `secretstores.kubernetes` components (`dapr-secrets`). All production state-store and pub/sub components (`deploy/dapr/statestore-*.yaml`, `deploy/dapr/pubsub-*.yaml`) declare `auth.secretStore: openbao` and bind credentials through `secretKeyRef` against the singleton `openbao` component (`deploy/dapr/secretstore-openbao.yaml`, `secretstores.hashicorp.vault/v1`, `vaultValueType: map`, `vaultKVUsePrefix: true`).

### Step 1: Seed Secrets and Apply Least-Privilege OpenBao Policies

Seed the logical secret maps defined in `deploy/dapr/openbao-secret-contract.yaml` under `secret/data/dapr/*` in OpenBao (`>= 2.7.2` or `2.6.x >= 2.6.5`), and apply the five read-only per-app HCL policies under `deploy/dapr/openbao/policies/` (`eventstore.hcl`, `eventstore-admin.hcl`, `eventstore-admin-ui.hcl`, `tenants.hcl`, `sample.hcl`).

### Step 2: Provision Bootstrap Inputs Outside the Lookup Cycle

Prefer a projected token volume at `vaultTokenMountPath: "/var/run/secrets/openbao/token"`. Only when no projected workload-identity token mount is available on the target cluster, create the documented bootstrap-only Kubernetes Secret (`openbao-bootstrap-token`) plus per-app startup-only `app-api-token` and `dapr-api-token` Secrets (see `samples/deploy/kubernetes/secrets-template.yaml`):

```bash
kubectl create secret generic openbao-bootstrap-token \
  --from-literal=token="${OPENBAO_BOOTSTRAP_TOKEN}" \
  -n hexalith
```

Do **not** store database, broker, signing, or OIDC client secrets in Kubernetes Secrets. Every per-app DAPR `Configuration` CRD (`deploy/dapr/accesscontrol*.yaml`) enforces `defaultAccess: deny` on both `openbao` and automatic `kubernetes` secret stores.

### Step 3: Apply the Singleton `openbao` Component and Dependent Components

```bash
kubectl apply -f deploy/dapr/secretstore-openbao.yaml -n hexalith
kubectl apply -f deploy/dapr/statestore-postgresql.yaml -n hexalith
kubectl apply -f deploy/dapr/pubsub-kafka.yaml -n hexalith
kubectl apply -f deploy/dapr/resiliency.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.eventstore-admin.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.eventstore-admin-ui.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.tenants.yaml -n hexalith
kubectl apply -f deploy/dapr/accesscontrol.sample.yaml -n hexalith
```

### Step 4: Verify Component Loading and Secret-Store Readiness

```bash
kubectl logs <eventstore-pod> -c daprd -n hexalith | grep "component loaded"
```

> **PowerShell (Windows):**
>
> ```powershell
> kubectl logs <eventstore-pod> -c daprd -n hexalith | Select-String "component loaded"
> ```

**Bootstrap Token Rotation:** `secretstores.hashicorp.vault/v1` does not automatically reload rotated Vault tokens. Rotate the OpenBao bootstrap token via a controlled DAPR sidecar rollout/restart, keeping readiness (`/ready` / `dapr-secretstore`) false until the replacement sidecar initializes `openbao` and validates declared runtime secrets before revoking the prior token.

### Subscriber and Monitor App IDs

The production pub/sub components reference `{env:SUBSCRIBER_APP_ID}` and `{env:OPS_MONITOR_APP_ID}` for external subscriber scoping. For minimal deployments without external subscribers, remove these entries from the `scopes`, `publishingScopes`, and `subscriptionScopes` fields in the pub/sub component YAML. This simplifies the deployment to only `eventstore` as the pub/sub user.

## Configure External OIDC Authentication

Kubernetes deployments require an external OIDC provider. Set the following environment variables on the `eventstore` Deployment:

```yaml
env:
    - name: Authentication__JwtBearer__Authority
      value: "https://login.microsoftonline.com/{tenant-id}/v2.0"
    - name: Authentication__JwtBearer__Issuer
      value: "https://login.microsoftonline.com/{tenant-id}/v2.0"
    - name: Authentication__JwtBearer__Audience
      value: "api://hexalith-eventstore"
    - name: Authentication__JwtBearer__RequireHttpsMetadata
      value: "true"
```

> **Critical:** Do **not** set `Authentication__JwtBearer__SigningKey`. A simultaneous `Authority` and `SigningKey` is rejected as ambiguous, and any Production symmetric-key configuration is rejected.

## Configure SignalR Redis Backplane Isolation

Kubernetes deployments that run more than one EventStore pod need a SignalR
Redis backplane if projection-change notifications must flow across replicas.
This Redis endpoint is separate from DAPR state store and pub/sub component
configuration.

Primary production policy is a dedicated Redis deployment per isolation
boundary. Set the connection string on the `eventstore` Deployment from a
Secret or platform secret provider:

```yaml
env:
    - name: EventStore__SignalR__Enabled
      value: "true"
    - name: EventStore__SignalR__BackplaneRedisConnectionString
      valueFrom:
          secretKeyRef:
              name: signalr-redis
              key: connection-string
```

If the platform owner approves a shared Redis exception, the secret value must
include a non-empty sanitized `channelPrefix=...` value. Substitute the real
password at deploy time (the `${REDIS_PASSWORD}` placeholder below is
illustrative — never store the literal token `<redacted>` as the password
component):

```text
redis-shared:6379,ssl=true,password=${REDIS_PASSWORD},channelPrefix=hesr.prod.eventstore.region-a
```

The prefix separates SignalR Redis pub/sub channels only. It does not replace
JWT claims, `ProjectionChangedHub.JoinGroup` authorization, query authorization,
or DAPR access-control policies. Record the deploy-time owner, redacted endpoint
identity, effective prefix decision, and different-prefix control evidence when
practical. See [Redis SignalR Channel Isolation](../operations/redis-signalr-channel-isolation.md).

### Microsoft Entra ID (Azure AD) Walkthrough

1. **Create an App Registration** in the Azure Portal:
    - Navigate to **Microsoft Entra ID** → **App registrations** → **New registration**
    - Set a name (e.g., `hexalith-eventstore-api`)
    - Set **Supported account types** as appropriate for your organization
    - No redirect URI is needed for a server API

2. **Expose an API scope:**
    - Go to **Expose an API** → **Add a scope**
    - Set the Application ID URI (e.g., `api://hexalith-eventstore`)
    - Add a scope named `access_as_user` (or your preferred scope name)

3. **Note the values** for your Deployment environment variables:
    - **Authority:** `https://login.microsoftonline.com/{tenant-id}/v2.0`
    - **Issuer:** `https://login.microsoftonline.com/{tenant-id}/v2.0`
    - **Audience:** `api://hexalith-eventstore` (the Application ID URI)

4. **Acquire a token** for testing (using client credentials or user flow):

    ```bash
    TOKEN=$(curl -s -X POST "https://login.microsoftonline.com/{tenant-id}/oauth2/v2.0/token" \
      -d "grant_type=client_credentials" \
      -d "client_id={client-id}" \
      -d "client_secret={client-secret}" \
      -d "scope=api://hexalith-eventstore/.default" | jq -r '.access_token')
    ```

> **PowerShell (Windows):**
>
> ```powershell
> $token = (Invoke-RestMethod -Method Post -Uri "https://login.microsoftonline.com/{tenant-id}/oauth2/v2.0/token" -Body @{grant_type="client_credentials"; client_id="{client-id}"; client_secret="{client-secret}"; scope="api://hexalith-eventstore/.default"}).access_token
> ```

### Troubleshooting OIDC

If you receive **401 Unauthorized** on all requests, check:

1. **Is the Authority URL reachable from inside the pod?** The pod must be able to reach the OIDC discovery endpoint at `{Authority}/.well-known/openid-configuration`. Test from inside the pod:

    ```bash
    kubectl exec <eventstore-pod> -n hexalith -- wget -qO- "https://login.microsoftonline.com/{tenant-id}/v2.0/.well-known/openid-configuration"
    ```

2. **Is SigningKey cleared?** If `Authentication__JwtBearer__SigningKey` is set in `appsettings.json` or environment variables, clear it explicitly:

    ```yaml
    - name: Authentication__JwtBearer__SigningKey
      value: ""
    ```

3. **Does the token `aud` claim match the Audience?** Decode the JWT at [jwt.ms](https://jwt.ms) and verify the `aud` claim matches the `Authentication__JwtBearer__Audience` environment variable.

4. **Is `RequireHttpsMetadata=true` but the OIDC endpoint uses a self-signed certificate?** Add the issuing CA certificate to the container trust store. Outside Development, disabling HTTPS metadata is rejected during startup.

## Deploy the Application

Follow this explicit ordering to avoid pod crash-loops from missing dependencies:

### Step 1: Create Namespace

```bash
kubectl create namespace hexalith
```

> Skip this step if the namespace was already created during [Apply DAPR Components](#apply-dapr-components).

### Step 2: Apply DAPR Component CRDs

Apply all selected DAPR components to the `hexalith` namespace (see [Apply DAPR Components](#apply-dapr-components) for component selection).

### Step 3: Seed OpenBao and Apply the Singleton `openbao` Component

Seed operational and application secrets in OpenBao, provision bootstrap-only inputs (`vaultTokenMountPath` or the documented `openbao-bootstrap-token` exception), and apply `deploy/dapr/secretstore-openbao.yaml` (see [Configure OpenBao Secret Store and Bootstrap Inputs (AD-24)](#configure-openbao-secret-store-and-bootstrap-inputs-ad-24)).

### Step 4: Deploy the Application

For production, render the Aspire Helm chart with `helm template`, apply and verify probes on the full 6-project Aspire graph with `deploy/probes.py k8s`, strip non-production workloads and bind validated `@sha256:` digests with `deploy/images.py`, and apply the verified manifest:

```bash
# Production deployment: probes on 6-project Aspire graph, then immutable image overlay
helm template hexalith ./publish-output/k8s -n hexalith \
  | python3 deploy/probes.py k8s > probed-k8s.yaml
python3 deploy/probes.py k8s --check < probed-k8s.yaml
python3 deploy/images.py apply k8s --evidence-dir /path/to/release-evidence < probed-k8s.yaml > prod-k8s.yaml
python3 deploy/images.py check k8s --evidence-dir /path/to/release-evidence < prod-k8s.yaml
kubectl apply -f prod-k8s.yaml -n hexalith
```

For staging or local development testing only (never production, because the raw Aspire Helm chart includes demo workloads and `:latest` defaults), you may install the chart directly:

```bash
# Staging/development-only: raw Aspire Helm chart without production image overlay
helm install hexalith ./publish-output/k8s -n hexalith
```

### Step 5: Wait for Pod Readiness

Pods may restart initially until DAPR components are loaded and the sidecar establishes connections:

```bash
kubectl get pods -n hexalith -w
```

Wait until all pods show `2/2` containers Ready (application + DAPR sidecar):

```text
NAME                          READY   STATUS    RESTARTS   AGE
eventstore-7d8f9b6c4-x2k9p   2/2     Running   0          45s
sample-5c4d7e8f9-m3n7q        2/2     Running   0          45s
```

> **Note:** If pods show `1/2` or `CrashLoopBackOff`, check the [Troubleshooting](#troubleshooting) section. Initial restarts are normal while DAPR components load.

## Verify System Health

### Application Health Endpoints

Port-forward to the eventstore Service:

```bash
kubectl port-forward svc/eventstore 8080:8080 -n hexalith
```

In a separate terminal, check the health endpoints:

```bash
# Full health check
curl -s http://localhost:8080/health

# Liveness probe
curl -s -o /dev/null -w "%{http_code}" http://localhost:8080/alive

# Readiness probe
curl -s http://localhost:8080/ready
```

### DAPR Sidecar Health

Port-forward directly to the eventstore pod for sidecar access:

```bash
kubectl port-forward pod/<eventstore-pod> 3500:3500 -n hexalith
```

```bash
# DAPR sidecar health
curl -s http://localhost:3500/v1.0/healthz
```

Alternatively, check sidecar health without port-forwarding:

```bash
kubectl exec <eventstore-pod> -c daprd -n hexalith -- wget -qO- http://localhost:3500/v1.0/healthz
```

### Verify Component Loading

Check DAPR sidecar logs for component loading confirmation (the sidecar container name is `daprd`):

```bash
kubectl logs <eventstore-pod> -c daprd -n hexalith | grep "component loaded"
```

> **PowerShell (Windows):**
>
> ```powershell
> kubectl logs <eventstore-pod> -c daprd -n hexalith | Select-String "component loaded"
> ```

The gateway metadata must show `statestore`, `operational-statestore` and `pubsub` loaded successfully.

### Quick Validation Checklist

| Check                 | Command                                | Expected               |
| --------------------- | -------------------------------------- | ---------------------- |
| DAPR installed        | `dapr status -k`                       | 4 system pods Running  |
| CRDs present          | `kubectl get crd \| grep dapr`         | 4+ DAPR CRDs           |
| All pods 2/2          | `kubectl get pods -n hexalith`         | All pods `2/2 Running` |
| `/health` returns 200 | `curl -s http://localhost:8080/health` | `Healthy`              |
| Can get token         | Token acquisition from OIDC provider   | Valid JWT              |
| Can submit command    | POST to `/api/v1/commands`             | HTTP 202 Accepted      |

## Send a Test Command

With the port-forward active (`kubectl port-forward svc/eventstore 8080:8080 -n hexalith`):

### Get an Access Token

Obtain a token from your external OIDC provider (example using Entra ID client credentials):

```bash
TOKEN=$(curl -s -X POST "https://login.microsoftonline.com/{tenant-id}/oauth2/v2.0/token" \
  -d "grant_type=client_credentials" \
  -d "client_id={client-id}" \
  -d "client_secret={client-secret}" \
  -d "scope=api://hexalith-eventstore/.default" | jq -r '.access_token')
```

> **PowerShell:**
>
> ```powershell
> $token = (Invoke-RestMethod -Method Post -Uri "https://login.microsoftonline.com/{tenant-id}/oauth2/v2.0/token" -Body @{grant_type="client_credentials"; client_id="{client-id}"; client_secret="{client-secret}"; scope="api://hexalith-eventstore/.default"}).access_token
> ```

### Submit a Command

```bash
curl -s -X POST http://localhost:8080/api/v1/commands \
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
> Invoke-RestMethod -Method Post -Uri "http://localhost:8080/api/v1/commands" -Headers @{Authorization="Bearer $token"} -ContentType "application/json" -Body $body
> ```

Expected response (HTTP 202 Accepted):

```json
{
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890"
}
```

### Verify the Event in the State Store

For PostgreSQL:

```bash
kubectl exec <postgres-pod> -n hexalith -- psql -U dapr -d eventstore -c "SELECT key FROM state WHERE key LIKE 'eventstore||%' LIMIT 5;"
```

For Cosmos DB, check the Azure Portal or use the Cosmos DB CLI to query the container.

## Where Is My Data?

Event data is physically stored in whatever backend the DAPR state store component points to. The application never accesses the backend directly — all reads and writes go through DAPR's state management API.

### PostgreSQL

DAPR creates a `state` table in the configured database. Each key-value pair becomes a row with columns for `key`, `value` (JSONB), `etag`, and `expiredate`. Keys follow the composite pattern: `eventstore||{tenant}||{domain}||{aggregateId}||events||{sequenceNumber}`.

### Azure Cosmos DB

Events are stored as documents in the configured container. Each document contains `id` (the composite key), `value` (the serialized state), and `_etag` for optimistic concurrency.

For the full backend compatibility matrix and key patterns, see [deploy/README.md](../../deploy/README.md#backend-compatibility-matrix).

## Resource Requirements

### Application Container Resources

| Component  | CPU Request | CPU Limit | Memory Request | Memory Limit |
| ---------- | ----------- | --------- | -------------- | ------------ |
| eventstore | 250m        | 1000m     | 256Mi          | 512Mi        |
| sample     | 100m        | 500m      | 128Mi          | 256Mi        |

> **Note:** .NET runtime respects container memory limits. Set at least 512Mi for eventstore to avoid GC pressure under load.

### DAPR Sidecar Resources (via Annotations)

| Sidecar            | CPU Request | CPU Limit | Memory Request | Memory Limit |
| ------------------ | ----------- | --------- | -------------- | ------------ |
| eventstore sidecar | 100m        | 300m      | 128Mi          | 256Mi        |
| sample sidecar     | 100m        | 300m      | 128Mi          | 256Mi        |

### Minimal Cluster Sizing

For running eventstore + sample + DAPR system pods + a state store + a pub/sub backend:

- **Nodes:** 2 nodes (or 1 node with equivalent resources)
- **RAM per node:** 4 GB minimum
- **Total cluster capacity:** ~8 GB RAM, ~4 CPU cores

### Performance Expectations

- Command submission latency: <50 ms p99
- End-to-end command lifecycle: <200 ms p99
- DAPR sidecar overhead: ~1–2 ms per building block call
- Default DAPR sidecar call timeout: 5 seconds
- Snapshot frequency: every 100 events (keeps rehydration to ≤102 reads)

> **Note:** HPA/KEDA auto-scaling configuration is out of scope for this walkthrough. See the Deployment Progression Guide (Story 14-4) for scaling strategies.

## Infrastructure Differences: Docker vs Kubernetes

| Aspect            | Docker Compose                                        | Kubernetes                                                     |
| ----------------- | ----------------------------------------------------- | -------------------------------------------------------------- |
| Sidecar injection | Manual container definitions in `docker-compose.yaml` | Annotation-based auto-injection by DAPR operator               |
| Component config  | File-mounted YAML via Docker volumes                  | Kubernetes CRDs applied via `kubectl apply`                    |
| Secret management | `.env` file (excluded from source control)            | Kubernetes Secrets with DAPR `secretKeyRef`                    |
| Networking        | Docker Compose network (service DNS)                  | Kubernetes Service DNS (`<svc>.<ns>.svc.cluster.local`)        |
| Scaling           | Manual `replicas:` in compose file                    | HPA (CPU/memory) or KEDA (event-driven)                        |
| Health checks     | Docker `HEALTHCHECK` directive                        | Kubernetes `livenessProbe` / `readinessProbe` / `startupProbe` |
| Image delivery    | Staging/dev local build or pinned `@sha256:` digests  | Immutable `ReleaseIdentity` `@sha256:` OCI index digest        |
| Authentication    | Keycloak container (local OIDC)                       | External OIDC provider (Entra ID, Okta, Auth0)                 |
| Service identity  | Docker network isolation                              | SPIFFE-based mTLS via DAPR Sentry                              |
| Manifest source   | `aspire publish` → `docker-compose.yaml`              | `aspire publish` → Helm chart                                  |

## Expose the Service

By default, the eventstore Service is only accessible within the cluster. To expose it externally:

### Kubernetes Ingress (nginx/traefik)

```yaml
apiVersion: networking.k8s.io/v1
kind: Ingress
metadata:
    name: eventstore-ingress
    namespace: hexalith
    annotations:
        nginx.ingress.kubernetes.io/rewrite-target: /
spec:
    ingressClassName: nginx
    tls:
        - hosts:
              - api.example.com
          secretName: tls-secret
    rules:
        - host: api.example.com
          http:
              paths:
                  - path: /
                    pathType: Prefix
                    backend:
                        service:
                            name: eventstore
                            port:
                                number: 8080
```

### LoadBalancer Service

For cloud environments (AKS, EKS, GKE):

```bash
kubectl patch svc eventstore -n hexalith -p '{"spec": {"type": "LoadBalancer"}}'
```

> **Note:** TLS termination should be configured at the ingress or load balancer level. Do not expose the eventstore HTTP endpoint directly to the internet without TLS.

## Backend Swap

The same zero-code-change backend swap principle from Docker Compose applies to Kubernetes. Swap the state store or pub/sub by applying a different DAPR CRD:

### Example: PostgreSQL to Cosmos DB

1. Delete the current state store component:

    ```bash
    kubectl delete component statestore -n hexalith
    ```

2. Apply the Cosmos DB state store (after adapting for `secretKeyRef`):

    ```bash
    kubectl apply -f deploy/dapr/statestore-cosmosdb.yaml -n hexalith
    ```

3. Create the Cosmos DB secrets:

    ```bash
    kubectl create secret generic cosmosdb-secrets \
      --from-literal=cosmosdb-url='https://myaccount.documents.azure.com:443/' \
      --from-literal=cosmosdb-key='<primary-key>' \
      --from-literal=cosmosdb-database='eventstore' \
      --from-literal=cosmosdb-collection='actorstate' \
      -n hexalith
    ```

4. Restart the pods to pick up the new component:

    ```bash
    kubectl rollout restart deployment eventstore -n hexalith
    kubectl rollout restart deployment sample -n hexalith
    ```

No application code was modified. Only the DAPR component CRD changed.

For the full list of supported backends and their environment variables, see [deploy/README.md](../../deploy/README.md#per-backend-configuration).

## Troubleshooting

### Sidecar Not Injecting

**Symptom:** Pods show `1/1` instead of `2/2` containers.

**Causes:**

- Missing DAPR annotations on the pod template — verify `dapr.io/enabled: "true"` is set at `spec.template.metadata.annotations` (not `metadata.annotations` on the Deployment itself)
- DAPR operator not running — check: `kubectl get pods -n dapr-system -l app=dapr-operator`
- Namespace mismatch — DAPR components must be in the same namespace as the application pods
- DAPR sidecar injector not running — check: `kubectl get pods -n dapr-system -l app=dapr-sidecar-injector`

### Component Load Failures

**Symptom:** Sidecar logs show component errors; health checks report `Unhealthy`.

**Causes:**

- Wrong namespace on `kubectl apply` — use `-n hexalith` on all component apply commands
- Missing OpenBao secrets or bootstrap token — verify `secretstore-openbao.yaml`, OpenBao policy paths (`deploy/dapr/openbao/policies/`), and the mounted `vaultTokenMountPath` (or bootstrap-only `openbao-bootstrap-token` Secret)
- CRDs not installed — verify: `kubectl get crd | grep dapr`
- Component YAML syntax errors — check sidecar logs: `kubectl logs <pod> -c daprd -n hexalith`

PowerShell equivalents:

- `kubectl get crd | Select-String dapr`

### Pod Crash Loops

**Symptom:** Pods show `CrashLoopBackOff` or repeated restarts.

**Causes:**

- **Missing environment variables** — check pod events: `kubectl describe pod <pod> -n hexalith`
- **ImagePullBackOff** — images not in registry or registry credentials missing. Check: `kubectl get events -n hexalith | grep Pull`
- **OOMKilled** — container memory limits too low. Check: `kubectl describe pod <pod> -n hexalith | grep "Last State"`. Increase memory limits in the Deployment spec
- **DAPR component failures** — sidecar cannot connect to state store or pub/sub. Check sidecar logs: `kubectl logs <pod> -c daprd -n hexalith`

PowerShell equivalents:

- `kubectl get events -n hexalith | Select-String Pull`
- `kubectl describe pod <pod> -n hexalith | Select-String "Last State"`

### DAPR Placement Service Issues

**Symptom:** Actor-based operations fail; commands time out.

**Fix:** Actors require the placement service. Verify it's running:

```bash
kubectl get pods -n dapr-system -l app=dapr-placement-server
```

### Service Invocation Failures

**Symptom:** eventstore cannot invoke the sample domain service.

**Causes:**

- `app-id` must match the Kubernetes Service name — verify the `dapr.io/app-id` annotation matches
- Namespace alignment — both pods must be in the same namespace, or use the full DNS name
- Access control policy — verify `accesscontrol.sample.yaml` allows eventstore to invoke the sample service and that `accesscontrol.yaml` is bound only to the EventStore sidecar

### 401 Unauthorized on All Requests

See [Troubleshooting OIDC](#troubleshooting-oidc) above. Common causes:

- `Authentication__JwtBearer__SigningKey` not cleared — the app uses symmetric key validation instead of OIDC
- Authority URL not reachable from inside the pod
- Token `aud` claim doesn't match the configured `Audience`
- `RequireHttpsMetadata=true` but OIDC endpoint uses self-signed certificate

### DAPR Dashboard

For visual inspection of components, sidecars, and configuration:

```bash
dapr dashboard -k
```

This opens a web dashboard showing all DAPR components, configurations, and sidecar status across the cluster.

## Next Steps

- **Next:** Azure Container Apps Deployment Guide (Story 14-3) — deploy to Azure Container Apps with native DAPR support
- **Related:** Deployment Progression Guide (Story 14-4) — scaling strategies, HPA/KEDA, multi-region
- **Related:** [DAPR Component Configuration Reference](../../deploy/README.md) — full backend compatibility matrix and per-backend environment variables
- **Related:** Security Model Documentation (Story 14-6) — production hardening topics including RBAC, NetworkPolicy, secret rotation, mTLS certificate management, container image security, and audit logging
- **Related:** [Architecture Overview](../concepts/architecture-overview.md) — system topology and DAPR building blocks
- **Related:** [Docker Compose Deployment Guide](deployment-docker-compose.md) — local Docker Compose deployment
- **Related:** [Quickstart Guide](../getting-started/quickstart.md) — run the system locally with Aspire
