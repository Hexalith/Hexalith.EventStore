# Deployment Guide — Hexalith.EventStore

> Code- and config-derived. See the hand-authored `docs/guides/deployment-*.md`,
> `docs/guides/deployment-progression.md`, `docs/guides/disaster-recovery.md`, and `deploy/README.md`.

## Container Images (8)

Built via **.NET SDK container support** — **no Dockerfiles**. Defaults centralized in
`Directory.Build.targets`; opt-in per project with `<EnableContainer>true</EnableContainer>` +
`<ContainerRepository>image-name</ContainerRepository>`.

Defaults: base `mcr.microsoft.com/dotnet/aspnet:11.0-alpine`, registry `registry.hexalith.com`,
non-root user `app`, port `8080`, and OCI labels (source/licenses/vendor). When no explicit tag
is supplied, the tag defaults to the mandatory provenance release version. Only
`src/Hexalith.EventStore` (`eventstore`) currently sets `<HexalithPublishContainer>true</HexalithPublishContainer>`
for multi-platform (`linux/amd64`, `linux/arm64`) release publishing; see
`deploy/immutable-image-matrix.yaml` and `docs/operations/immutable-production-images.md` for
production digest-only deployment (`repository@sha256:<64 lowercase hex>`) and `ReleaseIdentity`
verification.
Every `PublishContainer` invocation must pass the exact source commit, release
version, and build instant through `ContainerProvenanceSourceSha`,
`ContainerProvenanceReleaseVersion`, and `ContainerProvenanceCreated`; publication
fails closed when any is missing, and `ContainerProvenanceCreated` must be an exact
UTC RFC 3339 second so both child configs agree.

| Project | Image | Production Release Status |
|---------|-------|---------------------------|
| `src/Hexalith.EventStore` | `registry.hexalith.com/eventstore` | Published (`HexalithPublishContainer=true`, validated `ReleaseIdentity` `@sha256:`) |
| `src/Hexalith.EventStore.Admin.Server.Host` | `registry.hexalith.com/eventstore-admin` | Blocked unreleased (no `HexalithPublishContainer`) |
| `src/Hexalith.EventStore.Admin.UI` | `registry.hexalith.com/eventstore-admin-ui` | Blocked unreleased (no `HexalithPublishContainer`) |
| `src/Hexalith.EventStore.Operations` | `registry.hexalith.com/eventstore-operations` | Blocked unreleased (no `HexalithPublishContainer`) |
| `samples/Hexalith.EventStore.Sample` | `registry.hexalith.com/sample` | Excluded non-production demo |
| `samples/Hexalith.EventStore.Sample.Api` | `registry.hexalith.com/sample-api` | Excluded non-production demo |
| `samples/Hexalith.EventStore.Sample.BlazorUI` | `registry.hexalith.com/sample-blazor-ui` | Excluded non-production demo |
| `references/Hexalith.Tenants/src/Hexalith.Tenants` (submodule) | `registry.hexalith.com/tenants` | Externalized to `Hexalith.Tenants` / Platform contract |

```bash
# Staging/development-only local archive and push examples (production deploys validated @sha256: ReleaseIdentity digests).
# Publish one image to a local tar (no registry push).
# ContainerRegistry is cleared so the archived image is named `eventstore:<version>`
# rather than `registry.hexalith.com/eventstore:<version>`.
SOURCE_SHA="$(git rev-parse HEAD)"
RELEASE_VERSION="0.0.0-staging.sha${SOURCE_SHA:0:12}"
CREATED="$(date -u '+%Y-%m-%dT%H:%M:%SZ')"
SOURCE_URL="https://github.com/Hexalith/Hexalith.EventStore/commit/$SOURCE_SHA"
dotnet publish src/Hexalith.EventStore/Hexalith.EventStore.csproj \
  --configuration Release -t:PublishContainer \
  -p:ContainerRegistry= \
  -p:ContainerArchiveOutputPath=/tmp/eventstore.tar.gz \
  -p:ContainerImageTag="$RELEASE_VERSION" \
  -p:ContainerProvenanceSourceSha="$SOURCE_SHA" \
  -p:ContainerProvenanceReleaseVersion="$RELEASE_VERSION" \
  -p:ContainerProvenanceCreated="$CREATED" \
  -p:ContainerProvenanceReleaseUrl="$SOURCE_URL"

# Staging/development-only registry push (needs SDK_CONTAINER_REGISTRY_UNAME / _PWORD; never production)
dotnet publish src/Hexalith.EventStore/Hexalith.EventStore.csproj \
  --configuration Release -t:PublishContainer \
  -p:ContainerImageTag="$RELEASE_VERSION" \
  -p:ContainerProvenanceSourceSha="$SOURCE_SHA" \
  -p:ContainerProvenanceReleaseVersion="$RELEASE_VERSION" \
  -p:ContainerProvenanceCreated="$CREATED" \
  -p:ContainerProvenanceReleaseUrl="$SOURCE_URL"
```

EventStore image provenance uses the canonical GitHub repository URL. The release URL defaults to its declared version tag and can identify the exact source commit for an unpublished image. The documentation URL points to `README.md` at that commit.

The Admin.Cli is a **NuGet tool** (`PackAsTool`, `ToolCommandName=eventstore-admin`); the Admin.Mcp is
a standalone **exe** (no container).

## Aspire Publish Targets

The AppHost supports publish targets via `PUBLISH_TARGET`:

| Target | Output |
|--------|--------|
| `docker` | Docker Compose (`docker-compose.yaml` + `.env`) |
| `k8s` | Kubernetes (Helm charts / manifests) |
| `aca` | Azure Container Apps (Bicep) |

Aspire packages referenced: `Aspire.Hosting.Docker`, `Aspire.Hosting.Kubernetes`,
`Aspire.Hosting.Azure.AppContainers` and `Aspire.Hosting.Redis` use `17.0.0`; `Aspire.Hosting.Keycloak` uses `17.0.0-preview.1.26567.5`.

## DAPR Component Configuration (the deployment contract)

DAPR is the infrastructure abstraction: **swap the component YAML, change zero application code**
(NFR29). Production component files live in `deploy/dapr/`.

### State store (choose one)

| Backend | File | Env |
|---------|------|-----|
| PostgreSQL | `deploy/dapr/statestore-postgresql.yaml` | `POSTGRES_CONNECTION_STRING` |
| Cosmos DB | `deploy/dapr/statestore-cosmosdb.yaml` | `COSMOSDB_URL`, `COSMOSDB_KEY`, `COSMOSDB_DATABASE`, `COSMOSDB_COLLECTION` |
| Redis (dev) | AppHost `DaprComponents/statestore.yaml` | — |

Must be an **actor state store** (`actorStateStore=true`), `keyPrefix=none` so `eventstore-admin`
reads the same keys. Composite key pattern: `{tenant}||{domain}||{aggregateId}`.

### Pub/Sub (choose one)

| Backend | File | Notes |
|---------|------|-------|
| RabbitMQ | `deploy/dapr/pubsub-rabbitmq.yaml` | durable queues + DLX; `RABBITMQ_CONNECTION_STRING` |
| Kafka | `deploy/dapr/pubsub-kafka.yaml` | per-partition ordering (partition key not yet emitted) |
| Azure Service Bus | `deploy/dapr/pubsub-servicebus.yaml` | session ordering (SessionId not yet emitted) |
| Redis (dev) | AppHost `DaprComponents/pubsub.yaml` | — |

**3-layer scoping** in every pub/sub component: component `scopes`, `publishingScopes`,
`subscriptionScopes`. DAPR treats `*` literally — omit scopes for unrestricted access.

### Access control & resiliency

- `deploy/dapr/accesscontrol.yaml` (+ `.eventstore-admin`, `.sample`): per-service Configuration CRDs.
  **Production must be deny-by-default with mTLS**; self-hosted/dev mode is allow-by-default.
- `deploy/dapr/resiliency.yaml`: retry/timeout/circuit-breaker. Pub/sub circuit breaker opens on >5
  consecutive failures → triggers `AggregateActor` `PublishFailed` → drain recovery.
- `deploy/dapr/subscription-*.yaml`: declarative subscriptions with per-subscription dead-letter routing.

### Domain-service isolation (D4)

Domain services (`sample`, `tenants`) reference **no** state-store/pub-sub components (empty DAPR
resources path) — stricter than scoping alone. They interact only via DAPR service invocation from the
event store.

## Secrets

See `docs/ci-secrets-checklist.md`. Container push needs `SDK_CONTAINER_REGISTRY_UNAME` /
`SDK_CONTAINER_REGISTRY_PWORD`. State-store/pub-sub credentials come from env vars referenced in the
DAPR component YAML (production should use a DAPR secret store, not inline secrets).

## Auth in production

JWT bearer via OIDC discovery (`Authentication:JwtBearer:Authority` → Keycloak realm `hexalith-realm`).
Symmetric-key (`SigningKey`) is for dev/test only. Service-to-service calls use the composite "Hexalith"
scheme with trusted `dapr-caller-app-id` callers (`Authentication:DaprInternal:AllowedCallers`).
See `docs/guides/security-model.md`.

## Caveats from the scan

- Repository-owned automation lives under `.github/workflows/`; inspect the current release and
  integration definitions before relying on a particular image build or publication lane.
- Kafka partition keys and Service Bus SessionIds are **not yet emitted** by the event publisher, so
  strict per-key ordering on those brokers is not yet guaranteed (per `deploy/README.md`).
