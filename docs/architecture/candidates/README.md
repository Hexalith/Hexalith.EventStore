# EventStore architecture candidates

[The PostgreSQL state-store split](eventstore-postgresql-state-stores.yaml) is
the EventStore-owned logical declaration for Story 5.16. It records component
identities and scopes, the app settings that select the non-actor stores, and
the resiliency policy references for all three stores. The actor store is
selected by Dapr's actor flag and scope, so it has no app setting in
`bindings`. The component and resiliency path keys name inputs, not file paths.

The Server test harness compares the declaration with the module manifest's
gateway state bindings and the logical posture and state policy names from the
accepted Story 5.6 AppHost. The Tenants resiliency target is part of this
candidate. It is not present in the accepted AppHost resiliency file.

This file is not a Dapr resource or a deployment input. The [state-store
examples under `deploy/dapr`](../../../deploy/dapr) are legacy examples and do
not establish acceptance for the split. Story 5.7 owns production acceptance.
The declaration neither selects a Path C1 verifier nor establishes migration,
physical isolation, runtime parity, or production readiness. Invocation and
broker policy are outside this declaration and belong to Story 5.17.

## Story 5.17 invocation and delivery policies

[The invocation and delivery declaration](eventstore-invocation-delivery-policies.yaml)
is the EventStore-owned, review-only input for Story 5.17. It is not a Dapr
`Configuration`, `Component`, `Subscription`, or `Resiliency` resource.
`eventstore-review` and `eventstore-review.invalid` are fixture coordinates,
not a hosted namespace or SPIFFE trust domain. A matching ACL tuple establishes
only the intended service-invocation boundary. It does not authenticate a
human, workload, or actor method.

The focused `CandidateInvocationDeliveryPolicyTests` use these sources.

- The [module manifest](../../../module/hexalith.module-manifest.v2.json) and
  [EventStore's local receiving ACL](../../../src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.yaml)
  agree on the Tenants API's two exact POST routes. The accepted Story 5.5 trust
  boundary and the Tenants bootstrap caller distinguish the delegated-human
  command from the bound workload command, which separately requires a human
  bearer. The legacy EventStore ACL corroborates the former path and the
  manifest corroborates the latter. Neither is authorized by app ID alone.
- The [Tenants API wiring](../../../references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs)
  uses Dapr to invoke the EventStore [readiness route](../../../references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/EventStoreGatewayReadinessHealthCheck.cs)
  unless a direct readiness address is configured. The [deploy ACL](../../../deploy/dapr/accesscontrol.yaml)
  corroborates the exact `tenants-api` to `eventstore` `GET /ready` grant.
  The [Tenants bootstrap readiness check](../../../references/Hexalith.Tenants/src/Hexalith.Tenants/Bootstrap/TenantBootstrapAppReadiness.cs)
  requires exact `tenants` to `tenants` `GET /alive` self-invocation for both
  bootstrap paths. These are service-invocation grants for existing probes,
  separate from `appHealth`. Neither adds an anonymous route.
- The accepted [AppHost sidecar argument tests](../../../tests/Hexalith.EventStore.AppHost.Tests/Configuration/AppHostSidecarArgumentParityTests.cs)
  identify the three receiving workloads, their configuration bindings, and
  the enabled `/alive` probes. The local ACL files corroborate those
  configuration names, not their permissive defaults or wildcard grants. The
  protected Tenants domain-service POSTs are limited to corroborated command,
  query, replay, projection, and operational-index metadata calls. The
  [SDK route catalog](../../../src/Hexalith.EventStore.DomainService/EventStoreDomainServiceRoutes.cs)
  supplies the protected route definitions. AD-28 keeps discovery, framework
  configuration and health, subscription delivery, and actor callbacks outside
  the invocation grants. The declaration adds no anonymous operational route.
- The manifest's `pubsub` binding, [EventPublisher](../../../src/Hexalith.EventStore.Server/Events/EventPublisher.cs),
  [DeadLetterPublisher](../../../src/Hexalith.EventStore.Server/Events/DeadLetterPublisher.cs),
  and the [Dapr infrastructure inventory](../dapr-infrastructure-inventory.yaml)
  establish EventStore's producer role and separate producer-drain dead-letter
  publication. The [legacy Kafka example](../../../deploy/dapr/pubsub-kafka.yaml)
  corroborates the component identity and type only. Its topic examples and
  environment references, and the manifest's logical `eventstore-events`
  name, are not resolved topic grants. Explicit empty lists deny publish,
  subscribe, and callbacks in both scopes. They are **not** omitted Dapr
  metadata fields, which could default open. A separate [synthetic Kafka vector](../../../tests/Hexalith.EventStore.Server.Tests/DaprComponents/Fixtures/InvocationDelivery/synthetic-kafka.yaml)
  tests matching component membership, app, topic and callback, with separate
  producer dead-letter publishing and subscription authorization.
- The [AppHost](../../../src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml)
  and [deploy](../../../deploy/dapr/resiliency.yaml) resiliency reference names
  agree for the `eventstore` invocation target and the `pubsub` inbound and
  outbound bindings. The declaration uses the deploy tuning and preserves the
  unbounded inbound retry. State-store targets remain in Story 5.16.

Admin Server's inbound policy stays empty. Admin UI, local/sample callers,
test subscribers, non-bootstrap Tenants calls to EventStore, and other apps or
paths outside the corroborated set get no inferred grants. Platform and the
relevant workload and broker owners still need to supply the resolved trust
domain and namespace, any approved Admin UI contract, exact broker topics
and subscriber IDs, callback bindings, and separate dead-letter consumers
and broker permissions. Security custody stays in Story 7.6.

Run `CandidateInvocationDeliveryPolicyTests` and the existing Story 5.6
`AppHostSidecarArgumentParityTests` together for deterministic verification.
The former checks the declaration's enabled `/alive` bindings. The latter
checks the actual emitted AppHost sidecar arguments and detects binding drift.
Story 5.8 can consume both checks with the declaration.
Hosted renderings, loaded-sidecar parity, actual publish or delivery behavior,
and actor-type restrictions remain unproven here. Story 5.7 retains
production-path acceptance on the resolved profile. This slice neither selects
a Path C1 verifier nor authorizes deployment.

## Invocation-only Admin activity

[Story 5.18’s review delta](eventstore-admin-activity.yaml) applies to the
5.16 and 5.17 declarations above. It removes Admin’s operational state binding
and database access. It permits two GETs from Admin to EventStore under
default deny. Activity requires a human access token and an explicit tenant.
Readiness requires a separate workload assertion. The local AppHost explicitly
selects `AdminServer:Profile=Compatibility` for the existing state-backed API.

Admin defaults to `AdminServer:Profile=InvocationOnly`. Clients that expect
`PagedResult<StreamSummary>` or request 1,000 rows must explicitly retain
`Compatibility` until they migrate. Deploy the new owner and Admin response
contract together. Remove both `AdminServer:StateStoreName` and
`AdminServer:EventStoreDaprHttpEndpoint` from invocation-only configuration.

Call `GET /api/v1/admin/streams/GetRecentlyActiveStreams` with one explicit
`tenantId`, even for global administrators. A tenant named `all` selects
only that tenant. The optional `domain` narrows the selection. The new
`StreamActivityPage` defaults to 50 items and accepts `count` from 1 to 100.
On HTTP 429, Admin returns sanitized details and forwards valid retry delays
of up to 24 hours as whole seconds in `Retry-After`.

For the next page, send `continuationToken` with the same authority, tenant,
domain and count within five minutes of the first observation. Stop when the
token is null. Each page reads the latest bounded window, so `totalCount`
reflects that observation. An update can move an unseen stream ahead of the
cursor. Start a fresh traversal to see recent changes.

The invocation-only page reports `observedAtUtc`, `sourceStatus` and
`sourceAgeUpperBound`. The owner uses the newest verified activity internally.
The upper bound is five minutes for current data. For stale data it measures
from the start of the source UTC hour, capped at 24 hours. Only authorized
rows carry exact activity times. Admin readiness returns 503 when tenant or
resource authorization would require an actor call.

Story 5.8 should replay topology comparisons against the delta and the final
render. Story 5.7 should verify loaded receiver policy, cold start, replacement,
database isolation and persisted effects on the hosted profile. The
[verification record](../../../_bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-serve-tenant-stream-activity-through-invocation-only-admin-plan.md#verification)
covers a test bridge between application hosts with live Dapr and Redis
storage. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.
