# Check application health before promotion

Use HTTP GET on the application listener. Only the exact paths `/alive`, `/ready`
and `/health` are anonymous probes. The Admin UI Recovery page requires authenticated
human access at `/recovery`. Its dead letters page stays at `/health/dead-letters`.

- `/alive` checks the process. A failed Kubernetes liveness probe can trigger a
  restart after its failure threshold. Startup allows 30 samples two seconds apart.
- `/ready` evaluates traffic dependencies. HTTP 503 removes the instance from
  ready service endpoints. Healthy and degraded checks return 200. Aspire uses the
  same readiness path for observation and starts application peers in dependency
  order so they can agree on the route catalog. Infrastructure health waits still apply.
- `/health` adds diagnostics. A missing optional configuration store or unavailable
  publisher degrades this view. The gateway retains its local configuration and
  durable publication backlog. Production returns the aggregate state. Development
  also reports bounded names, durations, states and reason codes.

## Match the workload

Every row uses the three shared endpoints. The table lists dependencies in
addition to the host's authentication inventory, any required route catalog and
declared runtime secrets. A missing committed catalog or writer protocol keeps
the gateway unready. Keep dispatch fenced until the required owners agree.

| App ID | Dapr traffic into application | Readiness dependency | AppHost scope |
| --- | --- | --- | --- |
| eventstore | Invocation, actor callbacks and subscriptions | Sidecar, placement, actor store, operational store, channel token, writer protocol and conflict check | Local and publish |
| eventstore-admin | Invocation | Operational store through Dapr in compatibility mode, owner readiness in invocation-only mode | Local and publish |
| eventstore-admin-ui | None | Admin Server through Dapr | Local and publish |
| sample | Invocation | Outbound sidecar API | Local and publish |
| sample-api | None | Gateway through Dapr | Local and publish |
| sample-blazor-ui | None | Gateway through Dapr | Local and publish |
| tenants | Invocation | Sidecar and dedicated store | Local, deployed separately |
| tenants-api | None | Gateway | Local, deployed separately |
| eventstore-test-subscriber | Pub/sub | Sidecar and subscriber proof store | Development opt-in |
| eventstore-operations | Actor and delivery callbacks | Sidecar, placement, dedicated `operations-statestore` actor store and operations catalog when configured | Separate host outside this AppHost |

The local AppHost reserves sidecar-to-sidecar gRPC ports 21001 through 21005
for `eventstore`, `eventstore-admin`, `sample`, `tenants` and the optional subscriber,
respectively. Keep these ports free. Reusing the same address lets mDNS callers
reach a restarted receiver even while an earlier discovery record remains cached.
Private fixtures use their own discovery database and dynamic ports.

The domain SDK uses the receiver policy for EventStore domain modules. Configure
the application's own dependencies when adding a module. Dapr checks `/alive`
on inbound receivers every five seconds with a 500 ms timeout and a threshold
of three consecutive failures. One failed sample leaves traffic enabled.
A healthy sample restores traffic. Sidecars that only make outbound calls do
not poll the application. An unhealthy dependency must never stop the sidecar
from checking whether the application itself is alive.

## Open a protected UI

Use an authenticated reverse proxy for browser access. Configure its upstream
to the UI HTTPS endpoint shown in Aspire. The proxy must authenticate the user,
strip any client-supplied Authorization header and forward that user's valid
human bearer to this upstream only. Forward the same identity on asset requests,
Blazor negotiation and WebSocket upgrades. Use TLS and keep tokens out of URLs,
browser storage and logs. A direct anonymous request to the Aspire link returns
401. The UI's outbound API token does not authenticate the browser.

## Render and verify the deployment

Use Python 3.11 or later with PyYAML 6. Supply the six publish projects above
with their exact app IDs. The overlay accepts the app ID or the Aspire-generated
`<app-id>-deployment` as the Kubernetes Deployment name. Use the app ID for the
container name. Compose needs matching `-dapr` services
using list-form commands and shared application network namespaces. Configure
the application HTTP listener on container port 8080. Compose requires `wget`
in the application image. Its one health check observes readiness with a
60-second startup grace period. Compose alone does not remove unhealthy traffic.

1. Prepare the deployment's Dapr components, approved ACLs, credentials and images.
   Render the Helm templates with `helm template`. For Compose, resolve the
   environment and sidecar override with `docker compose config`. Each generated
   application port variable must resolve to 8080. The renderer rejects unresolved
   placeholders in HTTP listener settings.
2. Run the matching commands in a private deployment workspace. The renderer
   writes the full manifest to stdout. Keep that output out of logs and source control.

   ```bash
   python3 deploy/probes.py k8s < rendered.yaml > checked.yaml
   python3 deploy/probes.py k8s --check < checked.yaml
   python3 deploy/probes.py docker < compose.yaml > checked-compose.yaml
   python3 deploy/probes.py docker --check < checked-compose.yaml
   ```

3. Require exit code zero on the final manifest. Confirm the three HTTP status
   codes and a denial on a protected operation for every host. A denied downstream
   readiness call keeps the caller unready. Preserve ACLs and investigate the
   dependency. Never grant broad invocation access to make a probe pass.

Start each sidecar once its application container starts. Do not wait for
application readiness to start that sidecar. In long-form Compose dependencies
use `condition: service_started`. Supply `daprd` options as separate double-dash
arguments and values. The renderer preserves unrelated Dapr options.

The supplied production ACLs deny Admin UI invocation of Admin Server and
sample invocation of the gateway. Those demonstration callers will remain
unready under that policy. Use the local development profile for the demonstration.
The overlay checks probe parity only. The sample and UI projects are demonstration
workloads. Rendering a publish graph does not qualify human login, a production
security profile or runtime deployment.

## Verify a local run

Use an isolated checkout with the source projects for both Tenants hosts,
the local Dapr runtime, Redis, placement and the development HTTPS certificate.
Run these commands from the same directory in a disposable shell.

```bash
export UseHexalithProjectReferences=true EnableKeycloak=false EnablePubSubTestSubscriber=true
dotnet build tests/Hexalith.EventStore.IntegrationTests -c Debug -m:1
aspire start --non-interactive --no-build
aspire wait eventstore-admin-ui --non-interactive --timeout 100
python3 -B scripts/verify_live_probes.py
```

If Python does not trust the development issuer, pass `--ca` with the public
PEM exported by `dotnet dev-certs https --export-path "$TMPDIR/dev.crt" --format PEM`.
The source verification checks the exact dependency names. Leave both
Tenants flags off when you build from source.

To check the package profile, use a separate workspace, unset
`UseHexalithProjectReferences` and build both Tenants hosts and the EventStore
AppHost in Debug. Pass `--tenants-81` on every verifier call, including the
outage and recovery checks, for the pinned EventStore SDK 8.1.0 packages.
The compatibility writer numbers the checks. Expect four on `/ready` for
`tenants` and two for `tenants-api`, with one additional check on each
`/health` response. Use `--tenants-76` only for EventStore SDK 7.6.0 packages,
which have three and one readiness checks respectively.

Expect 200 on all nine liveness paths and 401 on all nine protected operations.
Admin Server and Admin UI are ready. The other seven hosts report 503 on
`/ready` and `/health` until the catalog, writer and downstream dependencies
are ready. The ordinary graph does not activate the catalog. Use the private
`ReceiverHealthTests` fixture to verify fully activated receivers.

To exercise failure and recovery on this disposable AppHost, stop the Admin
sidecar and wait for both Admin resources to report Unhealthy. The outage
check expects 503 from both hosts while their liveness and denials stay intact.
After restart, wait for both hosts to return 200 on consecutive readiness and
overall checks. Aspire samples asynchronously and can show an earlier result.

```bash
aspire resource eventstore-admin-dapr-cli stop --include-hidden --non-interactive
aspire describe --non-interactive
python3 -B scripts/verify_live_probes.py --admin-outage
aspire resource eventstore-admin-dapr-cli start --include-hidden --non-interactive
aspire wait eventstore-admin-ui --non-interactive --timeout 100
python3 -B scripts/verify_live_probes.py
aspire stop --non-interactive
```
