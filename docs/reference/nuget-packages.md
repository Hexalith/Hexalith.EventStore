[← Back to Hexalith.EventStore](../../README.md)

# NuGet Packages Guide

Guide to the manifest-driven Hexalith.EventStore NuGet package set — their purposes, dependency relationships, and which ones to install for your use case. This page is for .NET developers integrating Hexalith.EventStore into their projects.

> **Prerequisites:** [Architecture Overview](../concepts/architecture-overview.md) — you should understand the system topology before choosing packages.

Native AOT and IL trimming are not supported for these packages. See [Native AOT and IL Trimming Posture](aot-and-trimming-posture.md).

## Supported EventStore versions

All applications must be compatible with the EventStore v8 contracts. The minimum supported package version is **8.0.0**, including transitive EventStore dependencies. If you are upgrading an older application, align its EventStore packages on the same supported release, then restore, build and test the application.

The [release compatibility policy](../architecture/breaking-change-proposals/README.md) uses the signed 8.0.0 packages as its reference. The version floor applies to EventStore packages only.

## Package Overview

The current `tools/release-packages.json` manifest contains 14 packages, all versioned and validated as one release inventory. The package IDs are the rows in this table; packages outside this manifest are not release outputs.

| Package | Description | Primary Use Case | When to Install |
| --- | --- | --- | --- |
| Hexalith.EventStore.Contracts | Domain types plus public gateway wire DTOs, REST contract metadata, and ProblemDetails extension names | Define shared command/event/query contracts and build HTTP gateway request bodies | Foundational contract package for Hexalith integrations |
| Hexalith.EventStore.Client | Client abstractions, domain processor registration, read-model seams, and HTTP gateway client | Register domain processors or call the public command/query HTTP gateway | In UI, integration, external API host, or domain SDK consumer projects |
| Hexalith.EventStore.Server | Server-side domain processors, aggregate actors, DAPR state/pub-sub integration | Host command processing, state rehydration, persistence, and event publishing | In the hosting project that runs the event store server |
| Hexalith.EventStore.SignalR | SignalR client helper for projection change notifications | React to read-model invalidation signals in web or desktop clients | In clients that need live projection refresh |
| Hexalith.EventStore.Testing | In-memory fakes, gateway doubles, builders, and test helpers | Build deterministic tests for command/event and public gateway flows | In unit or integration test projects |
| Hexalith.EventStore.Testing.Integration | Descriptor fixtures for Platform-owned environments | Consume runner-owned domain-service endpoints | In declared Platform integration test suites |
| Hexalith.EventStore.Aspire | .NET Aspire hosting extensions for DAPR topology orchestration | Compose the local distributed topology in an Aspire AppHost | In your AppHost project for local development orchestration |
| Hexalith.EventStore.ServiceDefaults | Shared OpenTelemetry, health-check, HTTP-resilience, and service-discovery defaults | Apply the platform's observability/resilience defaults to a domain service or API host | Transitively via DomainService, or directly in dedicated API hosts |
| Hexalith.EventStore.DomainService | Domain-service host SDK — convention discovery, DAPR endpoints, query/projection/event-consumer seams, telemetry, health | Author a domain module with domain code plus a two-line host | The platform hosting reference a new domain-service host needs |
| Hexalith.EventStore.RestApi.Generators | Roslyn source-generator/analyzer package distributed under `analyzers/dotnet/cs` | Generate typed REST controllers from `ICommandContract` and `IQueryContract` messages | As an analyzer reference in dedicated external API host projects |
| Hexalith.EventStore.Gateway | Reusable command/query HTTP gateway components: MVC controllers, auth/RBAC, validation, middleware, health checks, OpenAPI helpers, and host registration extensions | Compose the EventStore command/query gateway surface in a host without referencing the container app project | In host applications that need to expose the EventStore gateway endpoints |
| Hexalith.EventStore.Admin.Abstractions | Admin service DTOs and interfaces shared by admin clients and services | Build admin UI, CLI, MCP, or server integrations against the admin contract | In admin-facing clients or implementations |
| Hexalith.EventStore.Admin.Cli | Packaged `eventstore-admin` .NET tool | Manage streams, projections, snapshots, backups, tenants, and health from the terminal | Install as a .NET tool for operators or CI/CD |
| Hexalith.EventStore.Admin.Server | DAPR-backed admin service implementations | Host reusable admin backend services for UI, CLI, and MCP surfaces | In the admin server host |

## Dependency Graph

```mermaid
graph TD
    Contracts[Hexalith.EventStore.Contracts]
    Client[Hexalith.EventStore.Client]
    Server[Hexalith.EventStore.Server]
    SignalR[Hexalith.EventStore.SignalR]
    Testing[Hexalith.EventStore.Testing]
    Aspire[Hexalith.EventStore.Aspire]
    ServiceDefaults[Hexalith.EventStore.ServiceDefaults]
    DomainService[Hexalith.EventStore.DomainService]
    TestingIntegration[Hexalith.EventStore.Testing.Integration]
    RestApiGenerators[Hexalith.EventStore.RestApi.Generators]
    Gateway[Hexalith.EventStore.Gateway]
    AdminAbstractions[Hexalith.EventStore.Admin.Abstractions]
    AdminCli[Hexalith.EventStore.Admin.Cli]
    AdminServer[Hexalith.EventStore.Admin.Server]

    Client --> Contracts
    Server --> Client
    Server --> Contracts
    SignalR --> Contracts
    Testing --> Client
    Testing --> Contracts
    Testing --> Server
    TestingIntegration --> Testing
    TestingIntegration --> Client
    TestingIntegration --> Server
    TestingIntegration --> DomainService
    DomainService --> Client
    DomainService --> ServiceDefaults
    Gateway --> AdminAbstractions
    Gateway --> Server
    Gateway --> Contracts
    Gateway --> ServiceDefaults
    AdminAbstractions --> Contracts
    AdminCli --> AdminAbstractions
    AdminServer --> AdminAbstractions
    AdminServer --> Contracts
```

<details>
<summary>Text description of the dependency graph</summary>

- **Contracts** is the root Hexalith package. It has no dependency on any other Hexalith.EventStore package, and its only intentional external package dependency is `Hexalith.Commons.UniqueIds` for ULID generation. It owns the implementation-neutral projection query contract and wire DTOs without referencing DAPR, gRPC, or protobuf packages.
- **Client** depends on Contracts.
- **Server** depends on both Client and Contracts.
- **SignalR** depends on Contracts and adds a lightweight helper over `Microsoft.AspNetCore.SignalR.Client`.
- **Testing** depends on Client, Contracts, and Server (it provides gateway doubles plus fake implementations of server-side components for integration testing).
- **Testing.Integration** builds on Testing, Client, and Server for descriptor-only fixtures. It has no Aspire hosting or domain-service bootstrap dependency.
- **Aspire** is fully independent — it has no dependency on any other Hexalith.EventStore package. It only depends on Aspire hosting libraries.
- **ServiceDefaults** is a shared service-configuration package (OpenTelemetry, health checks, HTTP resilience, service discovery). It is consumed transitively by the DomainService SDK.
- **DomainService** is the domain-service host SDK. It depends on Client and ServiceDefaults and bundles all hosting/DAPR-endpoint/discovery boilerplate so a domain-service host references this one package for platform hosting. It owns canonical command, replay, query, projection, operational-index, and domain-event subscription endpoint mapping; domain code supplies handlers and contracts. A domain may also own a contracts-only library when shared command/query identities are needed by the domain service, a dedicated generated API host, and UI metadata consumers.
- **RestApi.Generators** is an analyzer/source-generator package. It is consumed as an analyzer reference and does not expose runtime `lib/` assets.
- **Gateway** is the reusable command/query HTTP gateway composition library. It owns the MVC controllers, authentication/authorization helpers, validation pipeline, exception handlers, middleware, health checks, OpenAPI helpers, SignalR hub wiring, and service-registration extensions previously compiled only by the container host project. It depends on Server, Contracts, ServiceDefaults, and Admin.Abstractions.
- **Admin.Abstractions** depends on Contracts.
- **Admin.Cli** depends on Admin.Abstractions and is packed as the `eventstore-admin` tool.
- **Admin.Server** depends on Admin.Abstractions and Contracts and provides DAPR-backed admin service implementations.

</details>

> **Note:** Every package listed in `tools/release-packages.json` ships at the same semantic version. Install matching versions to avoid compatibility issues.

## Source vs Package Dependencies

Inside this repository, cross-repo Hexalith library dependencies use package mode by default in every configuration:

- Set `-p:UseHexalithProjectReferences=true` for an intentional source session. A `ProjectReference` is selected only when the root-declared submodule project exists; otherwise evaluation falls back to `PackageReference`.
- Package publication must use `-p:UseHexalithProjectReferences=false`.
- Source-owned package versions are pinned in `references/Hexalith.Builds/Props/Directory.Packages.props`; the root `Directory.Packages.props` is an import-only wrapper. The [EventStore authority validator](../../scripts/validate-eventstore-package-authority.ps1) checks declarations against the shared catalog.

`Hexalith.EventStore.*` packages must describe external Hexalith libraries as NuGet package dependencies, not
as source project edges.

This dependency selection is separate from local AppHost runtime discovery. In this repository, a plain
`aspire run` resolves `tenants` and `tenants-api` from `references/Hexalith.Tenants` when both host
projects exist there, otherwise from the sibling `../Hexalith.Tenants`, even while
`UseHexalithProjectReferences=false`. Both hosts must come from one complete checkout. On a fresh
standalone clone, initialize the package-version metadata and that checkout with
`git submodule update --init references/Hexalith.Builds references/Hexalith.Tenants`. When EventStore
is itself a submodule, use only the workspace root-declared dependencies; never initialize nested
submodules. Startup fails before launching resources if neither checkout contains both hosts. The
path-based resources are run-mode only and are excluded from publish/package graphs. Setting `UseHexalithProjectReferences=true` remains the explicit way
to compile against Tenants source, using the generated `Projects.*` metadata instead of the run-mode path
fallback.

## Which Packages Do I Need?

### Building a domain service

Install **DomainService**.

DomainService gives a domain module the SDK surface for convention discovery, DAPR endpoints, telemetry, health checks, query handlers, projections, read-model storage, cursor seams, and domain-event subscription endpoints. Domain modules should stay domain-centric and not re-implement hosting boilerplate: no domain-owned `*.AppHost`, `*.Aspire`, or `*.ServiceDefaults` projects, no custom projection/query actor, no custom read-model store or cursor codec, no custom health-check class, and no per-domain `ActivitySource` or `Meter`.

```bash
$ dotnet add package Hexalith.EventStore.DomainService
```

Domain-service hosts normally contain only the two-line platform host shape:

```csharp
builder.AddEventStoreDomainService();
app.UseEventStoreDomainService();
```

For full-replay projections, implement `IDomainProjectionHandler`; the SDK maps POST `/project`, validates duplicate projection domains at startup, and still yields when the application has already mapped a bespoke POST `/project` route.

For downstream domain-event consumers, register the consumer plumbing and typed handlers:

```csharp
builder.Services.AddEventStoreDomainEvents(typeof(MyEvent).Assembly, options => {
    options.PubSubName = "pubsub";
    options.TopicName = "my-domain.events";
    options.SubscriptionRoute = "/my-domain/events";
});

builder.Services.AddEventStoreDomainEventHandler<MyEvent, MyEventHandler>();
app.MapEventStoreDomainEvents();
```

The platform endpoint is decorated with DAPR topic metadata and uses message markers keyed by EventStore `messageId`. The default marker store is in-memory, which avoids implicit DAPR state-store topology requirements for generic consumers. It holds the post-handler `Dispatched` state in process memory only, so a restart between dispatch and completion loses the marker and the next delivery redispatches handlers. If the consuming service's sidecar has state-store access and needs durable processing markers, opt in explicitly:

```csharp
builder.Services.AddDaprEventStoreDomainEventMarkerStore();
```

The DAPR marker store persists markers scoped by topic, subscription route, and message id; it does not create a durable in-progress lease. After handlers succeed, it durably advances through `Dispatched` and then `Completed`. If final completion fails, the delivery remains retryable; redelivery of `Dispatched` completes the marker without decoding the payload or invoking handlers again. Marker reads use strong consistency, and checked ETag writes use first-write concurrency. The configured state component must support strong-consistency reads, ETags, and first-write concurrency.

The `Dispatched` state requires a coordinated rollout. Drain or stop all old consumers before enabling any new marker writer or reader, then deploy the compatible new cohort; do not run old and new consumers concurrently. Before rollback, let the new cohort finish every pending `Dispatched` marker to `Completed`; only then restart old consumers. Handlers must still be idempotent under at-least-once delivery, especially when multiple handlers subscribe to the same event type. Duplicate, unknown, skipped, and invalid payload outcomes are acknowledged, while handler failures release in-process markers and remain retryable. Domain modules should not write their own DAPR subscription routers, projection actors, marker stores, or duplicate-handling dictionaries unless they are replacing the platform seam intentionally.

### Running the event store server

Install **Contracts** + **Server**.

Server provides the aggregate actors, command routing, and DAPR state/pub-sub integration needed to host the event store processing pipeline.

```bash
$ dotnet add package Hexalith.EventStore.Contracts
$ dotnet add package Hexalith.EventStore.Server
```

### Calling the public HTTP gateway

Install **Contracts** + **Client**.

Contracts gives you the gateway request and response DTOs for `POST /api/v1/commands` and `POST /api/v1/queries`, including public query policy and response metadata types. Client gives you `IEventStoreGatewayClient`, which handles HTTP posting, `If-None-Match`, `304 Not Modified`, ProblemDetails mapping, typed query payloads, metadata propagation, and cancellation.

`QueryResponseMetadata.Lifecycle` carries the provenance-gated projection lifecycle. Use the Contracts-owned `ProjectionLifecyclePolicy` for the default consumer rule: only otherwise-authorized, projection-backed `Current` evidence permits mutation. Every other state fails closed by default, and `LocalOnly` is never projection-confirmed. The Client reconciles the body with `X-Hexalith-Projection-Lifecycle` on `200` and recovers bodyless `304` lifecycle only from that header.

```bash
$ dotnet add package Hexalith.EventStore.Contracts
$ dotnet add package Hexalith.EventStore.Client
```

Do not reference `Hexalith.EventStore` or `Hexalith.EventStore.Server` just to call the gateway. Those assemblies are runtime/internal boundaries for hosting EventStore. The command wrappers under `Hexalith.EventStore.Models` are compatibility-only delegates to the Contracts DTOs and are not the preferred downstream integration surface.

### Generating typed REST controllers for a domain

Create a dedicated external API host. Reference **Contracts** for message metadata, **Client** for `IEventStoreGatewayClient`, **ServiceDefaults** for host defaults, and **RestApi.Generators** as an analyzer package.

REST controllers are generated from `ICommandContract` and `IQueryContract` messages into dedicated external-facing API hosts. Interactive UI hosts consume EventStore Client libraries and must not host generated or hand-written per-message MVC command/query controllers.

If the domain service, external API host, and UI metadata consumers need the same message types, put those types in a contracts-only project. That project may be owned by the domain, but it must contain contracts only. Do not use a domain-owned contracts library to carry hosting, DAPR, state-store, telemetry, query/projection actor, or UI code.

When the generator discovers contracts from referenced assemblies, each generated route must be explicitly scoped. Set `RestRouteAttribute.ApiScope` to the external API scope and keep it aligned with the host's `RestApiAttribute.Tag`; otherwise the host can fail closed and omit the route.

```bash
$ dotnet add package Hexalith.EventStore.Contracts
$ dotnet add package Hexalith.EventStore.Client
$ dotnet add package Hexalith.EventStore.ServiceDefaults
$ dotnet add package Hexalith.EventStore.RestApi.Generators
```

When using a project reference during local development, reference the generator with analyzer metadata:

```xml
<ProjectReference Include="..\..\src\Hexalith.EventStore.RestApi.Generators\Hexalith.EventStore.RestApi.Generators.csproj"
                  OutputItemType="Analyzer"
                  ReferenceOutputAssembly="false" />
```

Generated controllers now name the shared `EventStoreHuman` policy. When upgrading
an existing generated API host, register shared HTTP security after its validated
bearer-token authentication and enroll the runtime boundary before authorization and
endpoint execution:

```csharp
using Hexalith.EventStore.ServiceDefaults.Authentication;

// Keep the host's existing shared JWT options validation and Bearer registration.
builder.Services.AddEventStoreHttpHostSecurity();

WebApplication app = builder.Build();
app.UseRouting();
app.UseEventStoreHttpHostSecurity();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapDefaultEndpoints();
app.Run();
```

`AddAuthorization()` alone does not supply the generated policy. Omitting runtime
enrollment fails startup. Every protected route must name a scheme-bound policy;
unclassified routes cannot rely on an authenticated fallback. The only anonymous
exceptions are exact health probes. Preserve the generated-action route-catalog
validation and outbound gateway registration. The sample API is the runnable
reference, with authenticated generated-host controls in `SampleApiHostMiddlewareTests`.

### Serving projection queries

Install **Contracts** in the project that exposes a downstream projection query method contract. DAPR actor hosting projects add DAPR actor packages themselves; pure gateway, Contracts, and Parties-style downstream client projects do not need DAPR packages to consume Contracts or gateway DTOs.

Contracts contains the public generic query boundary:

- `IProjectionActor` - the implementation-neutral projection query method contract EventStore invokes by method name.
- `QueryEnvelope` - the actor wire envelope with tenant, domain, aggregate, query type, payload bytes, correlation, user, and optional entity ID.
- `QueryResult` - the actor response with success flag, UTF-8 JSON payload bytes, error message, and optional projection type metadata.
- `ProjectionQueryETag` - derives strong, representation-bound self-routing validators for `QueryResponseMetadata.ETag` from a projection type and representation bytes.
- `ProjectionLifecycleState` and `ProjectionLifecyclePolicy` - the lossless lifecycle contract and default fail-safe consumer policy.
- `QueryAdapterFailureReason` - coarse adapter-edge categories such as `missing-payload`, `serialization-failure`, and `actor-response-mismatch`.

```bash
$ dotnet add package Hexalith.EventStore.Contracts
```

Do not reference `Hexalith.EventStore.Server` just to implement query serving. Server contains runtime implementations such as `CachingProjectionActor`, `EventReplayProjectionActor`, `QueryRouter`, and `QueryActorIdHelper`; those are EventStore internals or optional host-side helpers, not the downstream public adapter requirement.

Existing source that imported `QueryEnvelope`, `QueryResult`, or `IProjectionActor` from `Hexalith.EventStore.Server.Actors` should migrate to `Hexalith.EventStore.Contracts.Queries`. The data contract member names and order are preserved; the namespace move makes the public package boundary explicit.

Before ES9, documentation described projection query contracts as DAPR actor contracts. After ES9, `Hexalith.EventStore.Contracts` defines runtime-neutral query contracts and wire DTOs. DAPR actor packages are referenced only by hosting/adapter projects that execute those contracts through DAPR. Existing DAPR actor implementers should mirror the neutral `QueryAsync(QueryEnvelope)` method on their runtime-owned DAPR actor interface, because DAPR actor interface hierarchies must ultimately derive from `Dapr.Actors.IActor`. Removing `Dapr.Actors.IActor` inheritance from the public Contracts interface is source-compatible for consumers that only call or implement `QueryAsync(QueryEnvelope)`, but source/binary breaking for consumers that rely on `IProjectionActor` being assignable to `IActor`; release as a major-version change unless pre-1.0 compatibility rules explicitly apply.

Parties follow-up: after consuming an EventStore build with ES9, relax the Parties `ClientArchitecturalFitnessTests` leaked-set pin that expected the previous Contracts DAPR dependency.

### Testing your domain service or gateway caller

Install **Testing** (transitively pulls Client, Contracts, and Server).

Testing provides in-memory implementations, fake state stores, deterministic gateway doubles, and test builders so you can unit-test and integration-test your domain logic or gateway caller behavior without running DAPR, Aspire, or a live HTTP gateway.

```bash
$ dotnet add package Hexalith.EventStore.Testing
```

### Reacting to projection changes in a client

Install **SignalR**.

SignalR provides `EventStoreSignalRClient`, a small helper that connects to `/hubs/projection-changes`, joins projection groups, and automatically rejoins them after reconnects.

SignalR notifications are invalidation signals only. They do not contain projection data, ETags, command status, or a replay of missed signals. The Query API remains the authoritative source for current projection state.

Do:

- Query the HTTP Query API on initial load to establish baseline state.
- Re-query after known reconnect, browser resume, page restore, or known downtime.
- Treat `ProjectionChanged` as a refresh hint and use `If-None-Match` to keep unchanged cached UI state.

Do not:

- Treat SignalR notifications as projection data, command status, ETags, or replayed missed notifications.
- Rely on group rejoin to make a UI current after downtime.
- Document exact reconnect timing as an EventStore guarantee; timing comes from the configured SignalR retry policy.

```bash
$ dotnet add package Hexalith.EventStore.SignalR
```

### Local development with Aspire

Install **Aspire** in your AppHost project.

Aspire provides the `AddEventStore` hosting extension for orchestrating the full DAPR topology (event store server, sidecars, state stores, pub/sub) in your local Aspire development environment.

```bash
$ dotnet add package Hexalith.EventStore.Aspire
```

For resource-server JWT application-model composition that must select local run or external publish
settings, add the local security resource only in run mode and compose each project once with
`WithEventStoreJwtAuthentication`:

```csharp
HexalithEventStoreSecurityResources? localSecurity = builder.ExecutionContext.IsRunMode
    ? builder.AddHexalithEventStoreSecurity()
    : null;

parties.WithEventStoreJwtAuthentication(
    localSecurity,
    new HexalithEventStoreJwtAuthenticationOptions
    {
        PrimaryAudience = "hexalith-parties",
        ValidAudiences = ["hexalith-eventstore"],
        ExternalAuthority = "https://identity.example.com/realms/hexalith",
        ExternalIssuer = "https://identity.example.com/realms/hexalith",
    });
```

In run mode, the helper requires `localSecurity`, uses its Keycloak realm for authority and issuer,
adds the Keycloak reference/wait dependency, and follows the local `RequireHttpsMetadata` setting. In
publish mode, it does not add a Keycloak dependency and requires explicit absolute HTTPS authority and
issuer URIs without embedded user information. The primary audience is always emitted first in
`Authentication__JwtBearer__ValidAudiences`; duplicate audiences are removed in first-seen order and
blank audiences fail before the resource model is changed. Publish mode always requires HTTPS metadata,
and both modes clear `Authentication__JwtBearer__SigningKey` to prevent a configured symmetric key from
competing with authority-based validation. Authority and issuer URIs containing user information, a query,
or a fragment are rejected. Applying the helper more than once to the same project fails before the second
application changes the resource model, preventing stale indexed audiences from retaining unintended trust.

`HexalithEventStoreJwtAuthenticationOptions` is validation-only: it has no password, client secret,
signing key, or token fields. Operators must supply the external authority and issuer from non-secret
deployment configuration. This helper does not acquire tokens, configure service credentials, change
runtime JWT option binding, or prove that a particular AppHost publisher produces a secret-free deployable
manifest. Runtime consumption of the emitted valid-audience entries and publisher-specific manifest
hardening require separate host/runtime evidence.

Existing consumers can continue to use `WithJwtBearerSecurity` unchanged for local Keycloak composition.
To roll back adoption of the mode-aware surface, restore that legacy call and the previously selected
package version or source commit; retain the consumer's existing AppHost wiring until run and publish parity
has been accepted.

### Full stack (domain service + hosting + testing)

Install packages across your projects based on their role:

| Project                        | Packages          |
| ------------------------------ | ----------------- |
| Domain service host            | DomainService     |
| Downstream projection actor    | Contracts         |
| Event store host               | Contracts, Server |
| UI or integration client       | Client; SignalR when live projection refresh is needed |
| Dedicated external API host    | Contracts, Client, ServiceDefaults, RestApi.Generators (analyzer) |
| Test project                   | Testing           |
| Topology integration tests     | Testing.Integration |
| Aspire AppHost                 | Aspire            |

## Package Details

### Hexalith.EventStore.Contracts

Pure domain types plus stable public gateway wire contracts. This package contains `CommandEnvelope`, `EventEnvelope`, `DomainResult`, identity types, command/query gateway DTOs, validation DTOs, the implementation-neutral projection query contract, projection query wire DTOs, and stable ProblemDetails extension-name constants. It has no dependency on any other Hexalith.EventStore package and has a single external dependency for ULID generation.

**Key namespaces and types:**

- `Hexalith.EventStore.Contracts.Commands` — `SubmitCommandRequest`, `SubmitCommandResponse`, `CommandEnvelope`, `CommandStatus`, `ArchivedCommand`
- `Hexalith.EventStore.Contracts.Events` — `EventEnvelope`, `EventMetadata`, `IEventPayload`, `IRejectionEvent`
- `Hexalith.EventStore.Contracts.Identity` — `AggregateIdentity`, `IdentityParser`
- `Hexalith.EventStore.Contracts.Problems` — `GatewayProblemDetailsExtensions`
- `Hexalith.EventStore.Contracts.Queries` — `SubmitQueryRequest`, `SubmitQueryResponse`, `QueryPagingOptions`, `QueryFilter`, `QuerySort`, `QueryFreshnessPolicy`, `QueryResponseMetadata`, `QueryPagingMetadata`, `ProjectionQueryETag`, `QueryProblemReasonCodes`, `QueryWarningCodes`, `IQueryContract`, `QueryContractMetadata`, `IProjectionActor`, `QueryEnvelope`, `QueryResult`, `QueryAdapterFailureReason`
- `Hexalith.EventStore.Contracts.Results` — `DomainResult`, `DomainServiceWireResult`

**External dependencies:**

| Package                    | Version |
| -------------------------- | ------- |
| Hexalith.Commons.UniqueIds | see `references/Hexalith.Builds/Props/Directory.Packages.props` |

```bash
$ dotnet add package Hexalith.EventStore.Contracts
```

### Hexalith.EventStore.Client

DI registration, domain processor abstractions, the fluent `AddEventStore` extension method, and the high-level public gateway HTTP client.

**Key namespaces and types:**

- `Hexalith.EventStore.Client.Registration` — `EventStoreServiceCollectionExtensions`, `EventStoreHostExtensions`
- `Hexalith.EventStore.Client.Gateway` — `IEventStoreGatewayClient`, `EventStoreGatewayClient`, `EventStoreGatewayException`, `EventStoreQueryResult`
- `Hexalith.EventStore.Client.Handlers` — `IDomainProcessor`, `DomainProcessorBase`
- `Hexalith.EventStore.Client.Discovery` — `AssemblyScanner`, `DiscoveredDomain`
- `Hexalith.EventStore.Client.Conventions` — `NamingConventionEngine`
- `Hexalith.EventStore.Client.Configuration` — `EventStoreOptions`, `EventStoreDomainOptions`

**Gateway behavior:**

- `SubmitCommandAsync` posts Contracts `SubmitCommandRequest` to `/api/v1/commands` and returns typed `SubmitCommandResponse`.
- `SubmitQueryAsync` posts Contracts `SubmitQueryRequest` to `/api/v1/queries`, sends `If-None-Match` when supplied, maps `304` to `IsNotModified`, returns normalized unquoted ETag tokens, and exposes `QueryResponseMetadata` on typed and untyped query results.
- A query response envelope with `success: false` is treated as semantic gateway failure and throws `EventStoreGatewayException`.
- `EventStoreGatewayException` exposes `statusCode`, `title`, `type`, `detail`, `correlationId`, `tenantId`, `errors`, `reason`, `retryAfter`, and preserved ProblemDetails extensions.

**External dependencies:**

| Package                                   | Version |
| ----------------------------------------- | ------- |
| Dapr.Client                               | 1.19.1  |
| Microsoft.Extensions.Configuration.Binder | 10.0.14 |
| Microsoft.Extensions.Hosting.Abstractions | 10.0.14 |

```bash
$ dotnet add package Hexalith.EventStore.Client
```

### Hexalith.EventStore.Server

Aggregate actors, command routing, event persistence, state rehydration, and DAPR state/pub-sub integration. This package depends on both Client and Contracts because the server builds on the client-side registration and domain processor abstractions.

**Key namespaces and types:**

- `Hexalith.EventStore.Server.Actors` — `AggregateActor`, `ActorStateMachine`, `IdempotencyChecker`
- `Hexalith.EventStore.Server.Commands` — `CommandRouter`, `DaprCommandStatusStore`, `DaprCommandArchiveStore`
- `Hexalith.EventStore.Server.Events` — `EventPersister`, `EventStreamReader`, `SnapshotManager`, `EventPublisher`
- `Hexalith.EventStore.Server.DomainServices` — `DaprDomainServiceInvoker`, `DomainServiceResolver`
- `Hexalith.EventStore.Server.Pipeline` — `IRequestDispatcher`, `IRequest<TResponse>`, `IRequestHandler<TRequest, TResponse>`, `IPipelineBehavior<TRequest, TResponse>`, `SubmitCommandHandler`, `SubmitQueryHandler`
- `Hexalith.EventStore.Server.Configuration` — `ServiceCollectionExtensions`, `SnapshotOptions`

**External dependencies:**

| Package                | Version |
| ---------------------- | ------- |
| Dapr.Client            | 1.19.1  |
| Dapr.Actors            | 1.19.1  |
| Dapr.Actors.AspNetCore | 1.19.1  |

```bash
$ dotnet add package Hexalith.EventStore.Server
```

### Hexalith.EventStore.SignalR

Signal-only client helper for projection change notifications. This package is designed for read-model consumers that want to refresh cached or displayed projection data when the server announces a change. It wraps the hub connection and group membership mechanics, including internal group rejoin after reconnect. Applications still own current-state refresh by querying the HTTP Query API on initial load and after lifecycle events they can observe.

`EventStoreSignalRClientOptions.AccessTokenProvider` supplies bearer tokens for hub authentication. `RetryPolicy` controls SignalR reconnect behavior, and `ConfigureHttpConnection` customizes the underlying HTTP connection options. `ConfigureHttpConnection` runs after `AccessTokenProvider` is wired, so a delegate that sets `connectionOptions.AccessTokenProvider` will override the dedicated option — pick one place to supply the bearer token. The current helper does not expose a public reconnected event or callback for consumer refresh logic.

When naming projection types, use short names for compact ETags — see [Projection Type Naming](query-api.md#projection-type-naming).

**Key namespace and types:**

- `Hexalith.EventStore.SignalR` — `EventStoreSignalRClient`, `EventStoreSignalRClientOptions`

**External dependencies:**

| Package                             | Version |
| ----------------------------------- | ------- |
| Microsoft.AspNetCore.SignalR.Client | 10.0.14 |

```bash
$ dotnet add package Hexalith.EventStore.SignalR
```

### Hexalith.EventStore.Testing

Test helpers, in-memory fakes, deterministic gateway doubles, and builders for unit and integration testing. Depends on Server (not just Contracts) because it also provides fake implementations of server-side components like state stores and test builders. The public gateway fake APIs themselves reuse Contracts DTOs and Client result/exception types.

**Key namespaces and types:**

- `Hexalith.EventStore.Testing.Builders` — `CommandEnvelopeBuilder`, `EventEnvelopeBuilder`, `AggregateIdentityBuilder`, `EventStoreGatewayExceptionBuilder`
- `Hexalith.EventStore.Testing.Fakes` — `FakeEventStoreGatewayClient`, `InMemoryStateManager`, `FakeDomainServiceInvoker`, `FakeEventPublisher`
- `Hexalith.EventStore.Testing.Assertions` — `DomainResultAssertions`, `EventEnvelopeAssertions`, `StorageKeyIsolationAssertions`

`FakeEventStoreGatewayClient` records submitted command/query requests and supplied `If-None-Match` values. It can be configured for command accepted, command ProblemDetails failure, query success with metadata, query semantic failure, query ProblemDetails failure, not-modified with metadata, unavailable, stale/degraded, and deterministic cancellation paths.

`FakeProjectionActor` records public `QueryEnvelope` invocations and returns configurable public `QueryResult` values. Use it for downstream-style projection adapter tests without importing `Hexalith.EventStore.Server.Actors`. The broader Testing package still references Server for runtime test utilities such as aggregate actors, state stores, and pub/sub helpers; that dependency is not required by the public projection fake API surface.

**External dependencies:**

| Package      | Version |
| ------------ | ------- |
| Shouldly     | 4.3.0   |
| NSubstitute  | 6.2.0   |
| xunit.v3.assert | 4.0.2 |

```bash
$ dotnet add package Hexalith.EventStore.Testing
```

#### Attached fixture holds

The shared `TestEnvironmentDescriptor` fixture supports ready attached v1
handoffs only with its exact owner/environment/run and matching active unexpired
hold. Its existing request cancellation ends all fixture clients at the original
expiry; reconnects cannot renew it. Expired, ended, foreign and mismatched
snapshots refuse before clients are available. Owner fixture behavior and private
credential checks remain unchanged. Downstream attached qualification requires a
compatible published Testing package and Builds tool; source verification does
not change any accepted pin or qualify a hosted run.

### Hexalith.EventStore.Testing.Integration

Descriptor-only integration fixtures for Platform-owned environments. `TestEnvironmentDescriptorReader`
in **Testing** embeds the authoritative `hexalith.test-environment.v1` schema, validates strict bounded
UTF-8 JSON, policy, semantic identities and timing, and requires ready synthetic isolation and passed
required startup tasks before exposing endpoints. Credentials remain in the runner's private channel.

API migration: replace `AspireTopologyFixtureBase<TAppHost>` with `AspireTopologyFixtureBase` and
supply `TestEnvironmentEndpoint(ResourceId, ModuleId, EndpointName, Timeout, Authenticated)` entries
through `Resources`. There is no AppHost type, startup argument, port or prerequisite override.
`DaprDomainServiceTestFixtureBase` now requires explicit `DomainService` and `Sidecar` bindings;
`ConfigureDomain`, local host registration, `/process` mapping, captured host errors and
`SkipIfUnavailable` were removed. `DaprFact` never skips a missing handoff. Optional performance
opt-in remains separate.
Also removed: the public `DaprTestPrerequisites` class; the `AspireResource` record and the
`ExtraAppArgs`, `StartupTimeout`, `AlivenessEndpointPath`, `FixtureLockName`, `PrerequisitesAvailable`
and `SkipReason` members of the topology fixture; and the `AppId`, `RedisPort`, `DeadLetterTopic`,
`FixtureLockName`, `LastProcessException`, `LastProcessDiagnostic`, `PrerequisitesAvailable` and
`SkipReason` members of `DaprDomainServiceTestFixtureBase`. Its static
`BuildPrerequisiteFailureMessage`, `IsDaprInfrastructureStartupFailure` and `ToSupportSafeDiagnostic`
helpers remain available on `DaprDiagnostics`. `DaprPerformanceFact` now checks only its explicit
opt-in and no longer probes local DAPR. The validated descriptor is exposed as the fixture's
`Descriptor` property, so derived fixtures keep unqualified `Environment.GetEnvironmentVariable` calls.
Opt an endpoint into Dapr service invocation with `TestEnvironmentEndpoint { DaprInvocation = true }`
on an authenticated binding whose supplied URI is the canonical `/v1.0/invoke/<app-id>/method/<prefix>/`
prefix. Its `dapr-api-token` comes only from the runner's private `native-endpoint-credentials.json`
file next to the descriptor, named by `HEXALITH_TEST_ENDPOINT_CREDENTIALS_PATH`, readable only by its
owner and bound to the exact run, synthetic tenant, isolation, resource, module, endpoint and URI.
Requests are confined to that prefix, and target or credential header overrides are refused before sending.
Use `Client(resourceId, moduleId, endpointName)` when a resource exposes multiple endpoints;
`Client(resourceId)` remains available only for an unambiguous single declared endpoint.
Fixture disposal and finite request budgets cover streamed response bodies, including
`ResponseHeadersRead` consumers whose subsequent reads omit a cancellation token.

Run these suites through `hexalith-module test` so `HEXALITH_TEST_ENVIRONMENT_PATH` is an absolute
private descriptor file and the existing `HEXALITH_G4_RUN_ID`, `HEXALITH_G4_TENANT`,
`HEXALITH_G4_RESOURCE_NAMESPACE` and `HEXALITH_G4_ACCESS_TOKEN` channel agrees with its identity.
Missing, malformed, oversized, inconsistent or unready handoffs fail without allocating clients or
starting infrastructure. Exact resource/module/endpoint selection never infers a fallback. Clients
have finite request bounds, reject hosted endpoints and credential-bearing redirects, and cancel
outstanding requests on disposal. Disposal failures propagate; runner resources retain their owner.

Bootstrap remains private to the non-packaged EventStore repository integration tests. Frozen
consumer topology tests remain a separate compatibility lane. The fixture enforces the attached
hold expiry locally; hosted execution qualification, runner termination reporting and package
acceptance remain separate work. Timing validation preserves v1 hold and deadline arithmetic
without renewing any expiry.

```bash
$ dotnet add package Hexalith.EventStore.Testing.Integration
```

### Hexalith.EventStore.Aspire

.NET Aspire hosting extensions for DAPR topology orchestration. Fully independent — no dependency on any other Hexalith.EventStore package.

**Key namespace and types:**

- `Hexalith.EventStore.Aspire` — `HexalithEventStoreExtensions`, `HexalithEventStoreResources`,
  `HexalithEventStoreSecurityExtensions`, `HexalithEventStoreSecurityResources`,
  `HexalithEventStoreJwtAuthenticationOptions`

`HexalithEventStoreSecurityExtensions.WithEventStoreJwtAuthentication` selects local Keycloak validation
or explicit external validation from the Aspire execution mode, emits the primary and ordered unique valid
audiences, requires HTTPS metadata for publishing, and clears the signing-key override. The legacy
`WithJwtBearerSecurity` API remains available with its existing signature and local behavior.

**External dependencies:**

| Package                              | Version |
| ------------------------------------ | ------- |
| Aspire.Hosting                       | 17.0.0 |
| Aspire.Hosting.Keycloak              | 17.0.0-preview.1.26567.5 |
| Aspire.Hosting.Redis                 | 17.0.0 |
| CommunityToolkit.Aspire.Hosting.Dapr | 17.0.0-beta.1052 |

```bash
$ dotnet add package Hexalith.EventStore.Aspire
```

### Hexalith.EventStore.ServiceDefaults

Shared service configuration for domain services — OpenTelemetry observability, health checks, HTTP resilience, and service discovery defaults. Normally consumed transitively through the DomainService SDK rather than referenced directly.

**Key namespace and types:**

- `Microsoft.Extensions.Hosting` — `AddServiceDefaults`, `MapDefaultEndpoints`

**External dependencies:** OpenTelemetry (exporter/hosting/instrumentation), `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.ServiceDiscovery`.

```bash
$ dotnet add package Hexalith.EventStore.ServiceDefaults
```

### Hexalith.EventStore.DomainService

Domain-service host SDK. A domain-service host references this package for platform hosting, writes its domain code (aggregates, commands, events, projections, query handlers, validators, contracts, and domain-event handlers) and a two-line host, and gets all hosting, DAPR-endpoint, observability, discovery, read-model/cursor, projection, and domain-event consumer seams from the platform. A domain-owned contracts-only library is still allowed when shared command/query identities are needed by the domain service, a dedicated generated API host, and UI metadata consumers; keep that library free of hosting, DAPR, telemetry, state-store, cursor, query/projection actor, and UI code. Depends on Client and ServiceDefaults.

**Key namespace and types:**

- `Microsoft.AspNetCore.Builder` — `AddEventStoreDomainService`, `UseEventStoreDomainService`, `MapEventStoreDomainService`, `MapEventStoreDomainEvents`
- `Hexalith.EventStore.DomainService` — `IDomainQueryHandler`, `IDomainQueryResponsePolicy`, `IDomainProjectionHandler`, `EventStoreDomainTelemetry`, `DaprStateStoreHealthCheck`

`/query` returns HTTP 200 with the dispatched `QueryResult` by default. A host can register an `IDomainQueryResponsePolicy` to choose the HTTP response for that result; the SDK resolves one policy, so the last registration wins. The policy runs only after workload, sidecar and catalog admission, administrator verification and dispatch. It cannot change those refusals or the 503 returned when administrator verification is unavailable.

**External dependencies:** `Dapr.AspNetCore`, `Microsoft.AspNetCore.App` (framework reference).

```bash
$ dotnet add package Hexalith.EventStore.DomainService
```

### Hexalith.EventStore.RestApi.Generators

Roslyn source-generator/analyzer package for typed REST controller generation. It discovers `[assembly: RestApi(...)]` plus `ICommandContract` and `IQueryContract` messages annotated with `[RestRoute]`, then emits gateway-backed ASP.NET Core controllers.

Generated controllers inject `IEventStoreGatewayClient` and call the EventStore gateway. They must not call MediatR, domain services, DAPR actors, state stores, projection actors, or domain query dispatchers directly.

For referenced-contract discovery, `[RestRoute(ApiScope = "...")]` is the publication boundary. The value must match the consuming host's `RestApiAttribute.Tag`. Keep unscoped referenced contracts out of external API hosts unless the host intentionally has an empty tag and tests cover that behavior.

The package is analyzer-only: the generator DLL is distributed under `analyzers/dotnet/cs`, and the NuGet package does not expose runtime `lib/` assets.

```bash
$ dotnet add package Hexalith.EventStore.RestApi.Generators
```

### Hexalith.EventStore.Gateway

Reusable command/query HTTP gateway composition package for host applications. It packages the EventStore
gateway controllers, authentication, authorization, validation, middleware, health checks, OpenAPI helpers,
SignalR wiring, and host registration extensions so an application can host the EventStore gateway surface
without publishing packages outside the manifest-governed release inventory.

Use this package when building a gateway host. Use `Hexalith.EventStore.Client` from interactive UI hosts or
generated external API hosts that only need to call an existing gateway.

```bash
$ dotnet add package Hexalith.EventStore.Gateway
```

### Hexalith.EventStore.Admin.Abstractions

Admin service interfaces, DTOs, and the closed deferred-capability matrix (`DeferredCapabilityCatalog`, `AdminDeferredOperationProblem`) shared by the admin Web UI, CLI, MCP surface, and server implementations.

```bash
$ dotnet add package Hexalith.EventStore.Admin.Abstractions
```

### Hexalith.EventStore.Admin.Cli

Packaged .NET tool for operating EventStore from the terminal. It supports stream, projection, snapshot, tenant, and health operations with JSON/CSV/table output for humans and CI/CD. Registered `backup` subcommands are explicitly unavailable in this release (`Unavailable in this release.`, exit code `2`).

```bash
$ dotnet tool install --global Hexalith.EventStore.Admin.Cli
```

### Hexalith.EventStore.Admin.Server

DAPR-backed admin service implementations shared by the admin server host and higher-level admin surfaces.

```bash
$ dotnet add package Hexalith.EventStore.Admin.Server
```

## Versioning

The release package inventory is manifest-driven by `tools/release-packages.json`. Every package in that manifest uses automated semantic versioning via semantic-release. Release versions are derived from Conventional Commit history on `main`, then published under `v`-prefixed Git tags (for example, release `1.2.0` is tagged as `v1.2.0`).

Source-owned package versions are centralized in `references/Hexalith.Builds/Props/Directory.Packages.props`; the repository-root `Directory.Packages.props` imports it with only the [approved five-package servicing exception](#source-vs-package-dependencies). Every EventStore package in a release always ships at the same semantic version — there is no mix-and-match between release-package versions.

Versions outside Central Package Management are intentionally separate: `dotnet-tools.json` pins local .NET tools, `global.json` pins the SDK, the ephemeral package-consumer fixture generates an isolated project for package validation, and `.csproj.lscache` files are generated IDE caches rather than dependency declarations.

Browse all published packages on [NuGet.org](https://www.nuget.org/packages?q=Hexalith.EventStore).

## Next Steps

**Next:** [Command API Reference](command-api.md) — look up write-side endpoints with request/response examples

**Related:** [Query & Projection API Reference](query-api.md) | [API Reference](api/index.md) — auto-generated type documentation for all public APIs | [Architecture Overview](../concepts/architecture-overview.md) | [First Domain Service](../getting-started/first-domain-service.md) | [Quickstart](../getting-started/quickstart.md) | [Native AOT and IL Trimming Posture](aot-and-trimming-posture.md)
