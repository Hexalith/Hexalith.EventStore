[← Back to Hexalith.EventStore](../../README.md)

# Dapr Infrastructure Boundary

Use this guide when adding or changing an EventStore infrastructure operation. It records the project-wide AD-34 policy, summarizes the published machine-checked operation and actor-state inventory, and defines the evidence required before selecting a backend or accepting an exception.

The authoritative Builds-gitlink-bound inventory is [dapr-infrastructure-inventory.yaml](../architecture/dapr-infrastructure-inventory.yaml), the accepted-exception register is [dapr-infrastructure-exceptions.yaml](../architecture/dapr-infrastructure-exceptions.yaml), and automated enforcement runs in `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DaprInfrastructureBoundaryTests.cs`. Current repository conformance remains **`partial-unresolved`**: the repository proves static graph, compiled/linked/generated input, config, credential, and fixture guard coverage, while unresolved module gaps and Platform / Story 3.21 Phase B qualification remain open.

> **Prerequisites:** [Architecture Overview](architecture-overview.md), [DAPR Component Reference](../guides/dapr-component-reference.md)

## Required Boundary

EventStore application and shared runtime code must use suitable Dapr building blocks and components for persistence and actors, messaging, service invocation, configuration, secrets, bindings, scheduling/workflows, and cryptographic provider operations where applicable. This covers production libraries, hosts, samples, linked source, and generated-host inputs. Domain modules continue to consume platform seams and receive no direct persistence authority.

For an operation supported by a suitable Dapr interface, application code must not add a database driver, broker client, cloud SDK, provider HTTP call, provider connection string, or provider schema dependency. A missing SDK helper does not justify bypassing a supported Dapr API. A generic binding carrying application-owned SQL or provider protocols does not establish backend portability or override actor ownership.

Suitability means that the operation meets its required correctness, security, compatibility, and operational guarantees on an identified runtime/client/component profile. Record the guarantees and observed evidence. Convenience, familiarity, or an unmeasured performance preference is not a capability gap. Unknown suitability remains unresolved; a Dapr failure must never trigger silent direct-provider fallback.

Hexalith.Platform selects and configures concrete backends through Dapr components within the approved deployment profile and owns infrastructure lifecycle, provider faults, diagnostics and profile-specific qualification execution. EventStore declares required Dapr capabilities, supplies reusable contract tests and application assertions, and consumes Platform-supplied run-owned endpoints and exact loaded identities. Acceptance writes and reads traverse supported Dapr APIs and owning actor boundaries. A profile change still requires compatibility tests and separately authorized data migration where necessary. Qualify ETags, transaction scope, TTL, ordering, cancellation, retries, failure classification, identity, and isolation as applicable to the operation. Missing guarantees remain unresolved; sharing a physical backend does not create transactions across actors, state components, pub/sub, or external systems. Existing repository infrastructure fixtures are retained until an approved Platform replacement is validated and do not authorize new module-owned infrastructure or provider clients.

The planning authority is [PRD §8.4](../../_bmad-output/planning-artifacts/prd.md#84-dapr-infrastructure-boundary) and architecture AD-1/AD-3/AD-5/AD-23/AD-26/AD-34. This policy does not establish production readiness or replace the existing readiness, release, security, and consumer-authority gates.

## Evaluated Inventory Classification

The published [inventory](../architecture/dapr-infrastructure-inventory.yaml) covers the closed 74-project repository universe (22 `src/`, 6 `samples/`, 41 `tests/`, 1 `perf/`, 4 `tools/`; 64 projects in `Hexalith.EventStore.slnx`; 14 packable release packages in `tools/release-packages.json`), evaluated in both `Debug/source` and `Release/package` modes, including linked `<Compile>` inputs (`Gateway` 147 linked files, `Server` 171 linked `PayloadProtection` files, `ProductionProfileBridge` 38 linked files) and `RestApi.Generators` emitted-host inputs, bound to `references/Hexalith.Builds` gitlink `62ebf2f5dee1d18e635d7d32b521728482bdb7f0`. Every row is classified into one of seven buckets: `shipped-runtime`, `public-client-transport`, `telemetry-transport`, `provisioning-orchestration`, `test-tooling-diagnostics`, `accepted-scoped-exception`, or `unresolved`.

| Operation / edge | Classification bucket | Observed paths | Evidence and qualification posture | Owner / follow-up |
| --- | --- | --- | --- | --- |
| Aggregate event/snapshot, admission, and actor state (20 concrete actor types across `eventstore`, `eventstore-operations`, `DomainService` reminder hosts) | `shipped-runtime` | `src/Hexalith.EventStore.Server/Actors/`, `src/Hexalith.EventStore.Server/Events/`, `src/Hexalith.EventStore.Operations/Actors/`, `src/Hexalith.EventStore.DomainService/ReminderActor.cs` | Actor-owned mutations remain solely `IActorStateManager`-owned. Complete 20-actor-type and 5-out-of-band reader/writer matrix published in the inventory. Path C1 write-once/CAS trigger proof, DB role isolation, per-app `actorStateStore` separation, and AD-28 per-actor execution contexts remain unqualified. | EventStore persistence & Platform owners; Stories 4.16, 5.6, 5.7 |
| Non-actor control state, read models, checkpoints, and catalogs | `shipped-runtime` | `src/Hexalith.EventStore.Client/Projections/`, `src/Hexalith.EventStore.Server/Commands/`, `src/Hexalith.EventStore.Server/Projections/`, `src/Hexalith.EventStore.ServiceDefaults/Routing/` | Uses Dapr state APIs; currently aliases shared `statestore` component. Per-component ETag, TTL, transaction scope, and separation from actor `statestore` remain pending Stories 5.6/5.7. | Platform state & EventStore owners; Stories 5.6, 5.7 |
| Domain-event pub/sub (`pubsub.kafka/v1`) and service invocation | `shipped-runtime` | `src/Hexalith.EventStore.Server/Events/EventPublisher.cs`, `DeadLetterPublisher.cs`, `DaprDomainServiceInvoker.cs`, `deploy/dapr/pubsub-kafka.yaml` | Story 3.21 Phase A passed `12/12` Kafka vectors in CI run `46700491285` on `daprd 1.19.2`, but production disposition remains **`unqualified`** pending Story 3.21 Phase B Kubernetes `9/9` + Platform 4.17 `7/7` rehearsal and Story 5.7 ACL/mTLS parity. | Delivery & Platform broker owners; Stories 3.21, 5.7 |
| Application secrets (`openbao`) and rate-limit configuration (`configstore`) | `shipped-runtime` | `src/Hexalith.EventStore.Client/Secrets/DaprOpenBaoSecretProvider.cs`, `src/Hexalith.EventStore.Server/Commands/DaprSecretIdempotencyDigestKeyProvider.cs`, `src/Hexalith.EventStore/HealthChecks/DaprSecretStoreHealthCheck.cs`, `deploy/dapr/openbao-secret-contract.yaml`, `deploy/dapr/secretstore-openbao.yaml`, `src/Hexalith.EventStore/Configuration/DaprRateLimitConfigSync.cs` | Uses `DaprClient.GetSecretAsync("openbao", ...)` and `GetConfiguration`. Story 7.6 delivered canonical OpenBao contract, singleton component, HCL policies, default-deny secret scopes, bounded secret provider, `>= 2.7.2`/`>= 2.6.5` floor, Aspire local OpenBao, and live-sidecar proof; `configstore` remains absent and full Platform `production-profile.yaml` rendering remains Stories 5.7/3.19. | Security & Operations owners; Stories 7.6, 5.6, 5.7 |
| Dapr/Kubernetes payload DEK cryptography (`crypto.dapr.kubernetes.secrets/v1`) | `shipped-runtime` | `src/Hexalith.EventStore.PayloadProtection/DaprCryptography*.cs` (linked into `Server`) | Story 8.12 verified 14 isolated Kubernetes cases on `daprd 1.19.1` / `Dapr.Client 1.19.1`. Disabled by default; Server activation, Platform KEK custody, restore drills, and atomic 14-to-15 packaging remain gated by Stories 8.7 and 8.8. | Payload & Platform security owners; Stories 8.7, 8.8 |
| SignalR replica distribution (`signalr-replica-distribution`) | `accepted-scoped-exception` | `src/Hexalith.EventStore/SignalRHub/*`, `src/Hexalith.EventStore/Hexalith.EventStore.csproj`, `src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj` | Owner decision `2026-10-25` plus `2026-12-06` `single-maintainer-attested` pin refresh (`Microsoft.AspNetCore.SignalR.StackExchangeRedis` `10.0.13 -> 11.0.0`). Development/test opt-in only; grants zero production eligibility or Dapr fallback. | SignalR transport owner; [Story 2.13](../../_bmad-output/implementation-artifacts/2-13-dapr-notification-distribution-qualification.md) |
| Production payload key operations (`payload-production-key-operations`) | `accepted-scoped-exception` | `src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/` | Owner decision `2026-11-03` (historical SHA-256 digests preserved) plus `2026-12-06` `single-maintainer-attested` pin refresh (`Azure.Core` `1.64.0 -> 1.65.0`, `Azure.Identity` `1.21.0`, `Azure.Security.KeyVault.Keys` `4.10.2`). Non-packable deferred companion; live Azure custody and conformance remain unauthorized. | Payload/Architecture/Security/Operations/Release/Test owners; Story 8.6 |
| PostgreSQL append write-once & `StateRevision` CAS trigger (`postgresql-append-write-once-trigger`) | `accepted-scoped-exception` | `src/Hexalith.EventStore.Server/Actors/`, `deploy/dapr/` | Owner Path C1 decision `2026-11-29` (`single-maintainer-attested`). Zero application SQL, DB drivers, or credentials in C#; Platform owns DBA/migration-role PL/pgSQL trigger and DB role isolation. Production eligibility and G-APPEND stay blocked until Story 4.16 and Stories 5.6/5.7 pass. | EventStore & Platform owners; Stories 4.16, 5.6, 5.7 |
| External client HTTP, browser SignalR, OIDC/JWT, and generated REST API hosts | `public-client-transport` | `Gateway`, `SignalR`, `RestApi.Generators`, `Admin.UI`, `Admin.Cli`, `Admin.Mcp`, `Sample.Api`, `Sample.BlazorUI`, `ServiceDefaults/Authentication/` | Explicitly classified non-provider transport boundary. Generated controllers target `IEventStoreGatewayClient` only. Grants zero exemption for provider HTTP/SDK calls. | API, SignalR & Security owners; Stories 5.5, 5.11 |
| OpenTelemetry / OTLP telemetry export | `telemetry-transport` | `src/Hexalith.EventStore.ServiceDefaults/` (`OpenTelemetry.Exporter.OpenTelemetryProtocol` `1.22.0`) | Governed diagnostic transport subject to AD-10 redaction and cardinality budgets. Grants zero business-infrastructure bypass. | Observability owner; AD-10 production telemetry gate |
| Local orchestration, deployment templates, and Aspire libraries | `provisioning-orchestration` | `src/Hexalith.EventStore.AppHost/`, `src/Hexalith.EventStore.Aspire/`, `deploy/dapr/`, `samples/dapr-components/`, `samples/deploy/kubernetes/` | Aspire hosting packages (`Aspire.Hosting.Redis`, `Aspire.Hosting.Keycloak`, `Aspire.Hosting.Azure.AppContainers`, `Aspire.Hosting.Docker`, `Aspire.Hosting.Kubernetes`) are confined to orchestration projects and blocked from runtime libraries and generated hosts. AppHost-vs-`deploy/dapr/` discrepancies are tracked for Stories 5.6/5.7. | Platform deployment owner; Stories 5.6, 5.7, 3.19 |
| Test diagnostics, Path C1 fault injection, and benchmark seeding | `test-tooling-diagnostics` | `tests/Hexalith.EventStore.IntegrationTests/` (`SignalRRedisBackplaneRuntimeProofTests`), `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1Postgresql*`, `Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs` | Path-bounded test harnesses only. Never packed into runtime hosts and never substitute for Dapr-path acceptance readback (no blanket `tests/` exemption). | Test & persistence owners; Stories 4.16, 7.11 |
| Unresolved module boundary gaps (3 audit gaps) | `unresolved` | `Testing.Integration/TestEnvironmentStreamReader.cs`, `Platform.IntegrationTests/GatewayPersistenceTests.cs`, `Admin.Server/Services/DaprInfrastructureQueryService.cs` & `DaprConsistencyCommandService.cs` & `DaprBackupCommandService.cs` & `DaprHealthHistoryCollector.cs` | Direct `StackExchange.Redis` physical actor-key reads/probes and Admin generic-state/raw-HTTP actor-state fallbacks and `statestore` writes. Keeps `conformance_status: partial-unresolved` until repaired and validated. | Test, Admin & Platform owners; Stories 7.11, 5.6, 5.7, 3.18, 7.19 |

## Open Module Boundary Follow-ups

The 2026-11-09 ownership audit identified three unresolved paths that remain classified as **`unresolved`** in `docs/architecture/dapr-infrastructure-inventory.yaml` and keep overall AD-34 conformance at **`partial-unresolved`**:

1. **`Testing.Integration` direct Redis physical actor-key reader** (`src/Hexalith.EventStore.Testing.Integration/TestEnvironmentStreamReader.cs`, lines 34–78): packable release package directly references `StackExchange.Redis` and scans Dapr internal actor keys (`*||AggregateActor||{actorId}||{metadataKey}`). Assigned to Story 7.11 (Dapr-path repair) and Story 3.18 (compatibility classification).
2. **`Platform.IntegrationTests` direct Redis persistence probe** (`tests/Hexalith.EventStore.Platform.IntegrationTests/GatewayPersistenceTests.cs`): directly writes and reads Redis keys via `StackExchange.Redis` instead of asserting logical Dapr-path persisted end-state. Assigned to Story 7.11.
3. **`Admin.Server` private actor-key/raw-HTTP fallback and shared `statestore` writes** (`src/Hexalith.EventStore.Admin.Server/Services/DaprInfrastructureQueryService.cs` lines 601–615 and 645–655, `DaprConsistencyCommandService.cs` lines 792–796, `DaprBackupCommandService.cs`, `DaprHealthHistoryCollector.cs`): composes private actor keys via generic `GetStateAsync`, calls raw HTTP `v1.0/actors/.../state`, and writes admin state into the shared actor `statestore`. Assigned to Stories 5.6, 5.7, 3.18, and 7.19.

None of the three accepted exceptions (`signalr-replica-distribution`, `payload-production-key-operations`, `postgresql-append-write-once-trigger`) covers these paths. Until actual implementation and live/package validation pass, they remain unresolved blockers rather than accepted diagnostics or conformant helpers.

### Repository-Proven vs Platform / Story 3.21 Qualification Boundary

- **Proven by this repository today (Story 3.17):** closed 74-project / 14-release-package graph in `Debug/source` and `Release/package` modes, linked `<Compile>` and `RestApi.Generators` emitted inputs, static package/config/credential/call-site inventory bound to `references/Hexalith.Builds` gitlink `62ebf2f5dee1d18e635d7d32b521728482bdb7f0`, complete 20-actor-type and 5-out-of-band actor-state handoff matrix, AppHost-vs-`deploy/dapr/` discrepancy list, and deterministic negative/positive guard verification (`DaprInfrastructureBoundaryTests`).
- **Requires Platform qualification:** concrete Kubernetes/PostgreSQL/OpenBao/OIDC rendering into `deploy/dapr/production-profile.yaml` (Stories 5.7, 7.6, 3.19), DBA/migration-role Path C1 trigger installation and DB role separation (`eventstore` DML-only, `eventstore-admin` read-only) with Story 4.16 positive/adversarial/failover/barrier-removal proof, live alias exclusion and cross-namespace database refusal, live AD-28 actor-invocation per-type denial proof, Kubernetes crypto Secret custody and Server activation (Stories 8.7, 8.8), deferred Azure Key Vault custody/live conformance (Story 8.6), and coordinated multi-component + scheduler restore drills (Story 7.22).
- **Requires Story 3.21 Phase B + Platform 4.17 evidence:** `pubsub.kafka/v1` production disposition (Phase A passed `12/12` in CI run `46700491285`, but production stays `unqualified` pending Phase B Kubernetes `9/9` vectors and Platform 4.17 `7/7` rehearsal).

## Notification And Crypto Qualification

Historical Story 2.13 experiments compared Dapr pub/sub fan-out to locally connected hubs and the Azure SignalR output binding with the self-hosted Redis backplane. Local runs with two hosts and independent sidecars delivered the signal and the scoped detail to both hosts with matching persisted readback. Tenant denials, the metadata ceilings (16 entries, 2,048 serialized UTF-8 bytes), connection-reset and silent-discard outages, and fresh-endpoint replica restart also passed. Three gaps blocked a Dapr replacement:

1. **Tenant enrollment.** `pubsub.redis` treats the former wildcard subscription `*.*.projection-changed` as one literal stream, so concrete tenant topics are not delivered. Fan-out worked only with exact per-tenant subscriptions and an operator sidecar reload.
2. **Replica restart.** With stock daprd 1.18.x, the surviving host's remote actor call fails after a peer restarts on the same internal endpoint. Only a disposable patched runtime passed.
3. **Production profile.** The self-hosted Kubernetes target runs Dapr 1.18.1, below the AD-26 floor, with no durable broker or binding-capable issuer selected. Azure is outside MVP.

These experiments do not establish current support. Story 5.5 withdrew Dapr projection notification pub/sub because the callback does not independently verify the broker topic. Direct is the supported projection notification transport. This does not withdraw domain-event pub/sub or the SignalR Redis backplane.

On 2026-10-25 the owner accepted a scoped exception for the retained backplane instead, and on 2026-12-06 refreshed its exact package pin (`Microsoft.AspNetCore.SignalR.StackExchangeRedis` `10.0.13 -> 11.0.0`, `single-maintainer-attested`) without widening scope or granting production eligibility. Its paths, configuration keys, alternatives, and removal trigger are in the [register](../architecture/dapr-infrastructure-exceptions.yaml). Results, commands, and run identities are in the [Story 2.13 story](../../_bmad-output/implementation-artifacts/2-13-dapr-notification-distribution-qualification.md) per architecture AD-12.

Story 8.6 must qualify the exact Dapr runtime/client/crypto component for current-version discovery, exact-version wrap/unwrap, RSA-HSM-3072 and RSA-OAEP-256 validation, deterministic identity and least privilege, private connectivity, cancellation, combined retry budgets, typed failures, key custody, buffer ownership/zeroing, historical decryptability, and rollback. Component existence or an encrypt/decrypt happy path is insufficient. Dapr Crypto Scheme v1 must not replace frozen `pdenc-v2`/AAD bytes. The October detached Dapr amendment remains draft/unapproved. For the on-premises MVP successor, Story 8.12 verified `crypto.dapr.kubernetes.secrets/v1` with `Dapr.Client/Protos` and `daprd 1.19.1` across 14 isolated Kubernetes cases; Server activation and Platform KEK custody remain gated by Stories 8.7 and 8.8.

## Exception Decisions

On 2026-12-25 the Administrator approved the Builds v6.24.0 inventory and the three package pins below for local integration and validation only. Builds v6.24.2 retains these pins. Its catalog updates only Conversations from 2.6.0 to 2.6.1 compared with v6.24.1. The historical decisions above cover the earlier versions. The exception paths, operations and production restrictions stay unchanged.

The machine-validated [accepted-exception register](../architecture/dapr-infrastructure-exceptions.yaml) holds exactly three scoped decisions, enforced with strict `evaluatedVersion == registerPin` equality and zero drift carve-outs:

1. **`signalr-replica-distribution` (Story 2.13, accepted `2026-10-25`, pin refreshed `2026-12-06`):** Development/test opt-in `Microsoft.AspNetCore.SignalR.StackExchangeRedis` (`11.0.1`) confined to `src/Hexalith.EventStore/SignalRHub/*` and the `EventStore` / `Gateway` projects. No production eligibility or Dapr fallback.
2. **`payload-production-key-operations` (Story 8.6, accepted `2026-11-03`, `Azure.Core` pin refreshed `2026-12-06`):** Deferred, non-packable `src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/` companion pinned to `Azure.Core 1.65.1`, `Azure.Identity 1.21.0`, and `Azure.Security.KeyVault.Keys 4.11.0` (API `2025-07-01`). Preserves historical normative SHA-256 digests `fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394` (amendment), `360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e` (Core pin correction), and `a0a746aeab4de17c1b1b95cfa37fbf42a119e29af0c7354fe174d09512b389d9` (client-ID-only diagnostic supplement). Zero SDK dependencies enter `Contracts`, the `PayloadProtection` engine, or `Server`; live Azure custody, mutations, Server activation, release, and G5 remain unauthorized.
3. **`postgresql-append-write-once-trigger` (Story 4.16 Path C1, accepted `2026-11-29`):** Owner-approved Path C1 (`single-maintainer-attested`, [sprint-change-proposal-2026-11-29-readiness-decisions.md](../../_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29-readiness-decisions.md)) superseding Path A (Dapr 1.20 RC wait) and retiring the in-`daprd` HMAC erasure verifier. EventStore C# carries zero application SQL, DB drivers, or credentials and updates monotonic `AggregateMetadata.StateRevision` solely through `IActorStateManager`; Platform owns the DBA/migration-role PL/pgSQL trigger on Dapr's `state.postgresql/v1` table (`ERRCODE = '40001'` for retryable write-once/CAS conflicts, `ERRCODE = 'P0001'` for permanent contract violations, `sourceErasurePending` delete gate) and DB role isolation (Stories 5.6/5.7). Grants no production eligibility or G-APPEND closure prior to passing Story 4.16 and Stories 5.6/5.7 proofs.

Before introducing an operation-specific bypass, retain:

1. The operation, required guarantee, exact Dapr runtime/client/component profile, reproducible gap evidence, and alternatives considered.
2. The isolated adapter, exact allowed source/project/configuration paths, runtime credential boundary, owner, and review/removal trigger.
3. The architecture-owner decision and evidence reference, plus Security/Operations/compatibility decisions where applicable.
4. Guard validation proving the exception cannot authorize unrelated dependencies, linked/generated assets, raw HTTP, or credentials.

Unknown, missing, invalid, stale, or overbroad decisions stay unresolved and cannot supply conformance.

## Static Analysis Limits

`DaprInfrastructureBoundaryTests` provides deterministic static enforcement over the evaluated project graph, compiled/linked/generated inputs, configuration files, and YAML governance artifacts, and explicitly documents what static analysis alone cannot prove:

- **Dynamic assembly loading:** assemblies loaded at runtime via `AssemblyLoadContext`, `Assembly.LoadFrom`, or plugin paths are not visible to static MSBuild evaluation.
- **Reflection and dynamically emitted IL:** late-bound clients or reflection-constructed HTTP/SDK invocations bypass static call-site scans.
- **Native libraries and child processes:** P/Invoke shared libraries or external OS processes spawned outside evaluated `.csproj` packages are outside managed package-graph evaluation.
- **External NuGet package internals and unrestored transitive graphs:** the guard inspects direct `PackageReference` entries and resolved transitive NuGet libraries in `obj/project.assets.json` when restored, not decompiled IL inside third-party binaries. Unrestored projects lacking `obj/project.assets.json` are not transitive-NuGet-evaluated until restored.
- **Runtime-injected endpoints and secrets:** endpoints or credentials supplied solely via environment variables, Kubernetes Secrets, or external OpenBao/ConfigMaps cannot be statically enumerated from repository source files.
- **Live network egress enforcement:** static dependency and source scans do not prove runtime network egress enforcement; Kubernetes `NetworkPolicy`, Dapr mTLS/ACLs, and firewall controls require live Platform deployment qualification.
- **Unobserved conditional compilation branches:** default enforcement evaluates `Debug/source` and `Release/package` modes; ad-hoc custom preprocessor symbols (such as `PRIVATE_CATALOG_INVOCATION_PROOF` or `PUBLISHED_GATEWAY_HOSTED_TESTS`) require explicit opt-in evaluation.

## Next Steps

- **Inventory & guard:** [dapr-infrastructure-inventory.yaml](../architecture/dapr-infrastructure-inventory.yaml) · [dapr-infrastructure-exceptions.yaml](../architecture/dapr-infrastructure-exceptions.yaml) · `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DaprInfrastructureBoundaryTests.cs`
- **Downstream handoffs:** Story 5.6 (AppHost/Admin parity & state split), Story 5.7 (production per-app components, ACLs, DB role isolation), Story 4.16 (Path C1 write-once/CAS proof), Story 7.11 (Redis test-helper Dapr-path repairs), Story 3.21 Phase B (Kafka Kubernetes qualification), Stories 8.7/8.8 (Dapr/Kubernetes payload activation & packaging)
- **Related:** [Architecture Overview](architecture-overview.md), [DAPR Component Reference](../guides/dapr-component-reference.md), [Story 2.13 qualification](../../_bmad-output/implementation-artifacts/2-13-dapr-notification-distribution-qualification.md)

## Managed CI fixture routing

The approved CiCd migration preserves existing product fixtures until a validated
Platform replacement exists. `after-integration-tests` uses fixture-owned Dapr
1.18.2 sidecar/control-plane containers with unique names and loopback ports,
original private 1.18.4 compatibility archives, isolated 1.18.7 payload/catalog
executables, and the locked 1.19.1 Kubernetes crypto runtime with kind 0.31.0.
These fixtures leave the shared CI 1.19.1 infrastructure intact and retain their
existing ownership and cleanup obligations. The nightly broker matrix remains
non-promoting and cannot issue production authority.

Azure offline schema checks remain in ordinary CI with no Azure secrets. Real
Azure conformance runs only on explicit manual selection after green same-source
CI, using its designated private runner, approval environment, two named secrets
and exact owner-authority digest. Existing source, expiry, private-network,
resource/identity and custody checks remain authoritative; CI never provisions
Azure faults or synthesizes owner authority. See [CI routing](../ci.md).

When a typed gateway client sends to the configured Dapr HTTP endpoint, the SDK
requires its routing handler to run after all other request handlers. Register
`AddEventStoreDaprServiceInvocation` after authentication and forwarding
handlers. The client recognizes `DAPR_HTTP_ENDPOINT` and the loopback port
selected by `DAPR_HTTP_PORT`. A loopback HTTP address on the default port 3500
without either setting produces a warning because that address can also host a
direct gateway.
