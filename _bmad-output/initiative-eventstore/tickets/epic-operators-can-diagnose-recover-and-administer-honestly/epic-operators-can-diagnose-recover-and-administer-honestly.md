---
type: epic
title: Operators Can Diagnose, Recover, and Administer Honestly
parent: initiative-eventstore
covers:
- R13
- R15
- R34
- R35
- R38
- R39
- R41
- R42
- R43
- R44
- R47
- R48
- R49
- R51
- R52
- R53
- R54
sources:
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/archive-v6/epics.md
status: in-progress
---

# Operators Can Diagnose, Recover, and Administer Honestly

## Description

Operators can inspect delivery and projection evidence, recover poison events, use an accessible consolidated Admin UI, retrieve production secrets safely, and distinguish implemented, unavailable, accepted, and confirmed operations.

## Outcome

Operators can inspect delivery and projection evidence, recover poison events, use an accessible consolidated Admin UI, retrieve production secrets safely, and distinguish implemented, unavailable, accepted, and confirmed operations.

## Requirements

R1 (parent R13 / FR13): Generated REST controllers must live in dedicated external-facing API hosts, not interactive UI hosts; interactive UI hosts must consume EventStore client libraries directly.
R2 (parent R15 / FR15): The Tenants proof must move generated Tenants controllers to an external Tenants API host, while Tenants UI consumes client libraries and no longer hosts hand-written per-message controllers; any Tenants freshness, projection-version, ETag, or paging evidence shown by generated APIs or UI must come from the platform query metadata path. Platform-wide Tenants operations must use a distinct authenticated platform-operation scope and must not invent or route through a synthetic `system` tenant.
R3 (parent R34 / FR34): Delivery, admin, and deployment remediation must document at-least-once unordered delivery; add poison/dead-letter handling; bound in-memory deduplication; normalize admin claims; audit every state-mutating admin action; enforce the deferred Admin UI and endpoint rules in NFR15; provide the typed Admin boundary and consolidated FrontComposer/Fluent UI shell with required evidence, governance, and accessibility; add OpenBao-backed DAPR secret-store configuration for production operational and application secrets; require application retrieval through the DAPR Secrets API; restrict Kubernetes Secrets to documented bootstrap credentials when no approved mounted or projected credential mechanism is available, plus the separately approved FR37 Dapr/Kubernetes payload-KEK profile; the latter permits only operator-owned versioned crypto-key Secrets consumed by the scoped Dapr cryptography component and grants no application-secret retrieval exception; add readiness/app-health checks; apply the declared DAPR resiliency policies; require immutable image identity; and restore IntegrationTests CI coverage such that the lane runs on every push to `main` and asserts persisted state for at least the FR23, FR27, and FR30 paths.
R4 (parent R35 / FR35): Backlog capabilities must be tracked for GDPR aggregate erasure/tombstoning, Admin interactive OIDC login, an aggregate test kit, and REST generator hardening.
R5 (parent R38 / NFR1): Security must fail closed for public, internal, domain-service, projection-notification, and admin surfaces; no endpoint may rely only on network posture or caller-supplied admin flags. The only anonymous exceptions are the health/liveness/readiness probe endpoints (`/health`, `/alive`, `/ready`), which are explicitly pinned `AllowAnonymous` and support-safe (AD-16), and, on interactive UI hosts only, an enumerated set of static framework assets and authentication-protocol callback endpoints that carry no tenant, operational, or user data, each explicitly pinned `AllowAnonymous`, support-safe, and enumerated by endpoint-metadata tests (AD-16); the fail-closed default is never weakened to reach either exception.
R6 (parent R39 / NFR2): Tenant isolation must be preserved across state keys, actor IDs, topics, admin queries, generated REST APIs, SignalR groups, and deployment configuration. Every tenant-scoped request and `eventstore:tenant` grant must resolve exactly one explicit tenant through the shared canonicalizer, which performs invariant lowercase case normalization before comparison and authorization, then validates the 1-64-character grammar `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Mixed-case input is accepted only when this normalization yields the same single grammar-valid and authorized tenant. Missing, duplicate, conflicting-after-normalization, grammar-invalid, unauthorized, and reserved `system` tenant values must be rejected before routing, state access, status lookup, or resource-existence disclosure. Whitespace or other characters are not trimmed or repaired. Tenant provisioning must reject the reserved name `system` after normalization. Platform-wide operations use a distinct authenticated platform-operation scope; they must not synthesize a tenant.
R7 (parent R41 / NFR4): No committed configuration, including clearly named Development configuration, may contain a forgeable administrator signing key, username, password, credential, bearer token, decoded JWT payload, or other operational secret. Development and test credentials are injected only through this closed list of channels - .NET user-secrets, environment variables, runtime-generated test fixtures, and the Aspire AppHost parameter/secret mechanism - and cannot be loaded as a non-Development fallback. Adding a channel to this list requires a proposal.
R8 (parent R42 / NFR5): SignalR detail metadata must remain bounded and metadata-only: at most 16 entries and 2048 total UTF-8 bytes, as configured by `ProjectionChangeNotifierOptions.DefaultMaxDetailMetadataEntries` and `DefaultMaxDetailMetadataBytes`. The metadata dictionary is deliberately opaque and carries no allow-listed key set, so boundedness is enforced by entry count and byte size only. Framework logs must not expose metadata values above Debug level.
R9 (parent R43 / NFR6): Event delivery is at least once and unordered. Within its subscription, an external CloudEvents subscriber must deduplicate on the received `(source, id)` pair. The publisher sets `id` to the persisted event `MessageId`. The EventStore subscriber processor must deduplicate on that persisted `MessageId` within its subscription scope. Use `SequenceNumber` for ordering only where the addressed aggregate's domain semantics define it. Safety against duplicate and out-of-order delivery must be enforced and proven through the production projection dispatcher, handler, persistence, marker, and checkpoint path rather than only aggregate replay or transport-level tests.
R10 (parent R44 / NFR7): Event persistence and command processing must prevent silent data loss across five classes: (a) staged-state flush loss; (b) stale pipeline records; (c) append races; (d) committed-but-unpublished events; and (e) duplicate side effects across reservation, admission fencing, execution, recovery, expiry, compaction, restart, and concurrent hosts. A consumed idempotency key must never admit fresh execution when its replay result expires or its stored state becomes unreadable. A loss class is delivered only when an implemented guard or recovery prevents the loss within the supported operating envelope and production-path evidence proves that the guard or recovery prevents the loss. An out-of-scope declaration, deferral record, or test that merely observes the loss never satisfies NFR7 or SM11. The Story 4.11 current fence is an internal admission capability and must never be presented as class (c) provider-level append fencing or write-once storage.
R11 (parent R47 / NFR10): CI/CD must separate deterministic release-gate tests from live-sidecar/integration tests while preserving live-sidecar coverage in a dedicated lane.
R12 (parent R48 / NFR11): Package publishing must be manifest-driven and must not publish submodule packages or packages outside the EventStore release inventory.
R13 (parent R49 / NFR12): Backward compatibility is inventory-backed across all released public surfaces: .NET source and binary APIs and abstractions; generator attributes, diagnostics, generated source, OpenAPI, REST routes, status and metadata headers, and Problem Details codes; gateway and domain-service endpoints; event, command, query, and result envelopes and serialization formats; DAPR methods, topics, and CloudEvent wire contracts; and NuGet package identities, assets, dependencies, and target-framework compatibility. Additive changes require compatible baseline evidence; deprecations require a documented replacement and migration path; removals or incompatible source, binary, route, wire, serialization, or package changes require an approved breaking-change proposal and SemVer-major release. Release must fail unless API and wire baselines plus representative package-only consumers pass against the manifest-governed inventory. The SignalR signal-only contract, existing generic gateway APIs, and FR37 read formats remain protected members of this larger set rather than its boundary.
R14 (parent R51 / NFR14): Interactive UI hosts must not expose generated or hand-written per-message MVC command/query controllers; UI command/query flows consume client libraries.
R15 (parent R52 / NFR15): Admin must hide restore and import actions, including forms, file pickers and command-palette entries. Backup and compaction routes may show only read-only history or tracking with “Unavailable in this release.” For other deferred capabilities, hide actions without useful tracking context. Where tracking is visible, the action must be disabled or absent. On a retained deferred endpoint, authentication, tenant authorization and bounded request validation precede capability disclosure. Failures return their ordinary safe responses. Only a request that passes all three checks receives typed HTTP `501 Not Implemented` with the safe reason, message, correlation and tracking context. No deferred request invokes a downstream operation, admits a mutation audit, creates a job or changes state.
R16 (parent R53 / NFR16): Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.
R17 (parent R54 / NFR17): Operational hardening must use the canonical DAPR `openbao` component for production operational and application secrets. Dependent DAPR components must use `secretKeyRef` with `auth.secretStore: openbao`; application code must use the DAPR Secrets API; and per-application access must be default-deny. OpenBao bootstrap credentials are platform inputs and may use Kubernetes Secrets only when no approved mounted or projected mechanism is available. A separately approved FR37 payload-protection profile may use dedicated, versioned Kubernetes Secrets through crypto.dapr.kubernetes.secrets/v1 for software KEK custody. Application code accesses cryptographic operations through Dapr and never retrieves those private keys. This exception does not move ordinary operational/application secrets, tokens or unrelated internal-proof keys out of OpenBao. Operational hardening must also support DAPR app-health checks and readiness-tagged health checks; the resiliency policy set defined in `deploy/dapr/resiliency.yaml` - retries `defaultRetry`, `pubsubRetryOutbound`, `pubsubRetryInbound`; timeouts `daprSidecar`, `pubsubTimeout`, `subscriberTimeout`; circuit breakers `defaultBreaker`, `pubsubBreaker` - applied to the `eventstore` app and the `pubsub` and `statestore` components; immutable image tags; and documented crypto-shred boundaries.

## Done when

- The mapped requirements and each executable story acceptance criterion in the source epic are satisfied under the existing verification and approval rules.

## References

- Parent — _bmad-output/initiative-eventstore/initiative-eventstore.md
- Accepted planning scope — _bmad-output/initiative-eventstore/archive-v6/epics.md, Epic 7
