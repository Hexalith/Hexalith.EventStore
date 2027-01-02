# Pin immutable production container images

Production workloads must deploy immutable OCI image-index digests in the exact
form `repository@sha256:<64 lowercase hex>`. Mutable tags such as `latest`,
`staging-latest`, SemVer-only tags, Git-SHA-only tags, branch names, provider
channels, local image names, single-platform child digests, image config
digests, and unresolved template variables fail production validation before
any workload mutates.

`deploy/immutable-image-matrix.yaml` is the canonical image inventory for
EventStore workloads, DAPR sidecars and control-plane services, OpenBao, data
stores, brokers, and externalized platform dependencies. `deploy/images.py`
enforces the matrix, provenance verification, overlay rendering, runtime
image-ID readback, rollback safety, and documentation checks.

## Image ownership and matrix posture

Only projects that opt into `<HexalithPublishContainer>true</HexalithPublishContainer>`,
have an explicit manifest inventory entry and AD-22 identity mapping, publish
conforming `linux/amd64` and `linux/arm64` OCI release evidence, and record a
validated OCI image-index digest in a canonical `ReleaseIdentity` may appear in
a production profile. An AppHost resource entry or a `<ContainerRepository>`
property alone does not make a project a released registry artifact.

| Workload or service | Repository or external contract | Platforms | Production posture | Update owner |
| --- | --- | --- | --- | --- |
| `eventstore` | `registry.hexalith.com/eventstore` | `linux/amd64`, `linux/arm64` | Validated `ReleaseIdentity` OCI index digest (`@sha256:...`) | Hexalith.EventStore Release Owner |
| `eventstore-admin`, `eventstore-admin-ui`, `eventstore-operations` | `registry.hexalith.com/eventstore-*` | `linux/amd64`, `linux/arm64` | Blocked unreleased (no `HexalithPublishContainer` or AD-22 release evidence) | Hexalith.EventStore Release Owner |
| `sample`, `sample-api`, `sample-blazor-ui` | `registry.hexalith.com/sample*` | `linux/amd64`, `linux/arm64` | Excluded non-production demonstration workloads | Hexalith.EventStore Maintainers |
| `docker-dashboard`, `k8s-dashboard`, `keycloak`, `eventstore-test-subscriber` | Dev/local tooling only | Local/dev only | Excluded non-production resources (strip from production overlays) | Hexalith.Platform / EventStore Maintainers |
| `tenants`, `tenants-api` | `registry.hexalith.com/tenants*` | `linux/amd64`, `linux/arm64` | Externalized to `Hexalith.Tenants` and Platform contract | Hexalith.Tenants Release Owner |
| `daprd`, `dapr-operator`, `dapr-injector`, `dapr-sentry`, `dapr-placement`, `dapr-scheduler` | `ghcr.io/dapr/*` | `linux/amd64`, `linux/arm64` | Pinned multi-arch digests from `deploy/dapr/qualification/runtime-lock-1.19.3.json` | Hexalith.Platform DAPR Runtime Owner |
| `openbao` | `quay.io/openbao/openbao` | `linux/amd64`, `linux/arm64` | Pinned 2.7.3 multi-arch digest (`>= 2.7.2` or `2.6.x >= 2.6.5` floor) | Hexalith.Platform Security Owner |
| `postgresql` | `docker.io/library/postgres` | `linux/amd64`, `linux/arm64` | Pinned multi-arch digest or Platform-managed PostgreSQL service | Hexalith.Platform Data Owner |
| `kafka` | `docker.io/apache/kafka` | `linux/amd64`, `linux/arm64` | Pinned 4.3.1 multi-arch digest or Platform-managed Kafka service | Hexalith.Platform Messaging Owner |
| `redis`, `rabbitmq` | `docker.io/library/redis`, `docker.io/library/rabbitmq` | `linux/amd64`, `linux/arm64` | Excluded non-production in AD-26 MVP (reviewed CI/local/qualification digests pinned; Redis dev/test only including SignalR backplane; RabbitMQ deferred outside MVP Kafka profile) | Hexalith.Platform Data / Messaging Owner |
| `cosmosdb`, `servicebus`, `external-oidc` | Managed cloud / external HTTPS OIDC | N/A | Externalized platform-owned contract | Hexalith.Platform Cloud / Identity Owner |

## Verify `ReleaseIdentity` provenance before promotion

Every EventStore production digest derives from one unmodified canonical
`ReleaseIdentity` document and its retained raw OCI bytes:

1. Validate the canonical matrix against the live repository projects,
   `tools/release-packages.json`, `deploy/dapr/qualification/runtime-lock-1.19.3.json`,
   and pinned OpenBao/PostgreSQL/Redis controls:

   ```bash
   python3 deploy/images.py validate-matrix
   ```

2. Verify the candidate `ReleaseIdentity` and raw OCI index, `linux/amd64` and
   `linux/arm64` child manifests, image configs, provenance labels
   (`org.opencontainers.image.source`, `revision`, `version`, `url`,
   `documentation`, `created`, and `artifact.created`), exact 14-package
   inventory, workflow/Builds authority, single expected codec identity, and
   both immutable-child `/alive` health smokes:

   ```bash
   python3 deploy/images.py verify-provenance \
     --evidence-dir /path/to/release-evidence \
     --expected-digest "sha256:<64 lowercase hex>"
   ```

3. Never promote a failed or rejected release. Historical releases `v3.75.0`
   and `v3.94.1` remain permanently non-authorizing failed evidence and are
   blocked automatically by `deploy/images.py`.
4. Distinguish lifecycle states explicitly across tooling and deployment
   records:
   - `prepared`: local or candidate evidence assembled and structurally verified; grants no release or deployment authority.
   - `externally_authorized`: separately bound durable external authorization record verified alongside release provenance.
   - `deployed`: immutable index digest rendered and applied to the target environment with an attributable deployment record.
   - `verified`: post-rollout runtime image-ID readback matches the approved index or recorded platform child and controller status is converged.

Local verification never performs registry publication or cluster deployment and
never grants external authority.

## Render and validate production overlays

Aspire publishers emit development defaults (empty `.env` image placeholders,
`values.yaml` `:latest` tags, and `docker-dashboard` / `k8s-dashboard` with
mutable tag `17.0`). When composing with `deploy/probes.py`, run
`deploy/probes.py <target>` and `deploy/probes.py <target> --check` on the
full 6-project Aspire publish output **first**, then pipe the probed manifest
into `deploy/images.py apply <target>` (which strips the five unreleased/demo
workloads, Aspire dashboards, and non-production Redis/RabbitMQ services while
binding validated `@sha256:` digests) and validate with
`deploy/images.py check <target>`:

```bash
# Docker Compose: probes on 6-project Aspire graph, then immutable production overlay
docker compose config | python3 deploy/probes.py docker > probed-compose.yaml
python3 deploy/probes.py docker --check < probed-compose.yaml
python3 deploy/images.py apply docker --evidence-dir /path/to/release-evidence < probed-compose.yaml > prod-compose.yaml
python3 deploy/images.py check docker --evidence-dir /path/to/release-evidence < prod-compose.yaml

# Docker Compose .env pre-check
python3 deploy/images.py check docker-env --evidence-dir /path/to/release-evidence < .env

# Kubernetes / Helm: pre-check values, run probes on 6-project chart, then immutable overlay
python3 deploy/images.py check k8s-values --evidence-dir /path/to/release-evidence < values.yaml
helm template hexalith ./publish-output/k8s -n hexalith | python3 deploy/probes.py k8s > probed-k8s.yaml
python3 deploy/probes.py k8s --check < probed-k8s.yaml
python3 deploy/images.py apply k8s --evidence-dir /path/to/release-evidence < probed-k8s.yaml > prod-k8s.yaml
python3 deploy/images.py check k8s --evidence-dir /path/to/release-evidence < prod-k8s.yaml

# Azure Container Apps Bicep parameters
python3 deploy/images.py check aca --evidence-dir /path/to/release-evidence --params prod.bicepparam
```

Validation fails closed before workload mutation with a support-safe JSON
diagnostic naming `resource` and `evidenceCategory`. No default tag, local image
cache, previous deployment value, registry tag lookup, or override flag fills a
missing or invalid image reference.

## Verify runtime conformance after deployment

Do not treat manifest text or a green rollout status alone as runtime proof.
Inspect actual running container image IDs (Kubernetes
`status.containerStatuses[].imageID`, Docker `RepoDigests`, or ACA active
revision digest) together with requested manifest text and controller
convergence status:

```bash
python3 deploy/images.py verify-runtime \
  --evidence-dir /path/to/release-evidence \
  --observation /path/to/runtime-observation.json
```

Each observed container image ID must resolve to the exact approved OCI index
digest or the exact recorded child manifest digest for its observed platform
(`linux/amd64` or `linux/arm64`) within the validated index chain. The
observation JSON uses two closed top-level keys (`deploymentRecord` with
`recordId`, `environment`, `timestamp`, `authorizedDeploymentRecord`,
`lifecycleState`, `supersededRecordId`; and `workloads` entries with
`workload`, `platform`, `requestedImage`, `controllerStatus`,
`observedImageId`). Any mismatch between requested manifest text, controller
status, observed platform child, or runtime image ID fails verification
instead of reporting `verified`.

## Roll back without tag mutation

Roll back by selecting a previously validated immutable digest and its canonical
`ReleaseIdentity` together with retained compatible configuration and verified
schema/downgrade evidence:

```bash
python3 deploy/images.py rollback \
  --target-evidence-dir /path/to/prior-release-evidence \
  --request /path/to/rollback-request.json \
  --post-rollout-observation /path/to/post-rollout-observation.json
```

Rollback rules:

1. Reference the prior `repository@sha256:<64 lowercase hex>` index digest
   directly. Never retag, delete, overwrite, or re-resolve a historical release
   tag.
2. Require retained compatible configuration (`configurationDigest`) and
   verified schema/downgrade evidence (`schemaDowngradeEvidence`). When
   downgrade evidence is absent, rollback blocks instead of claiming safety.
3. Emit a new attributable deployment record (`newDeploymentRecordId` citing
   `supersededDeploymentRecordId`, operator, timestamp, and authorized
   deployment record).
4. Re-run runtime image-ID readback against the rollback target after rollout
   before marking the rollback `verified`. The rollback request JSON uses
   closed top-level keys (`newDeploymentRecordId`,
   `supersededDeploymentRecordId`, `environment`, `workload`, `targetImage`,
   `operator`, `reason`, `timestamp`, `authorizedDeploymentRecord`,
   `tagMutationAttempted`, `compatibilityPosture`).

## Validate documentation continuously

Scan deployment guides, getting-started docs, and sample templates to prevent
mutable tags or rejected releases from re-entering copy-pastable production
paths:

```bash
python3 deploy/images.py scan-docs
```
