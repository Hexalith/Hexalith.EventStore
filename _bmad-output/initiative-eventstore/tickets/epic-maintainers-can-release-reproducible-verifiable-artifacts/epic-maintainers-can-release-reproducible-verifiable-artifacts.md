---
type: epic
title: Maintainers Can Release Reproducible, Verifiable Artifacts
parent: initiative-eventstore
covers:
- R5
- R8
- R17
- R18
- R19
- R20
- R21
- R22
- R23
- R32
- R34
- R36
- R38
- R39
- R43
- R46
- R47
- R48
- R49
- R52
- R53
- R54
sources:
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/archive-v6/epics.md
status: in-progress
---

# Maintainers Can Release Reproducible, Verifiable Artifacts

## Description

Maintainers can build, test, package, publish, and verify EventStore independently of local checkout state, reject invalid candidates without granting authority, and prove exact package and deployed-runtime lineage for a conforming release.

## Outcome

Maintainers can build, test, package, publish, and verify EventStore independently of local checkout state, reject invalid candidates without granting authority, and prove exact package and deployed-runtime lineage for a conforming release.

## Requirements

R1 (parent R5 / FR5): The platform must provide generic persisted read-model lifecycle and write contracts with ETag-aware reads/writes, coordinated read-model and sequence/checkpoint erasure, and detail/index batch writes, or an equivalent approved by the architecture owner and recorded in `architecture.md`. Batch behavior must define partial-failure recovery, idempotency, ordering, flush completion, optimistic concurrency, DAPR behavior, and deterministic in-memory testing semantics.
R2 (parent R8 / FR8): The platform must provide Aspire, telemetry, and health-check extensions for domain modules, including `AddEventStoreDomainModule`, convention telemetry, and DAPR state-store health checks.
R3 (parent R17 / FR17): Live DAPR sidecar tests must be tagged and removed from the per-push release gate, then run in a dedicated integration workflow with sidecar warm-up and readiness retry.
R4 (parent R18 / FR18): `DaprETagService` must allow an overridable actor request timeout while preserving the production default.
R5 (parent R19 / FR19): Root-declared Git submodules must live under `references/`, and solution, project, documentation, Aspire metadata, and LLM instruction paths must resolve through the `references/` layout.
R6 (parent R20 / FR20): The Aspire Keycloak resource must be named `security` while preserving Keycloak as the implementation technology and updating fixtures/resource lookups accordingly.
R7 (parent R21 / FR21): Cross-repo Hexalith library dependencies use source project references only when `UseHexalithProjectReferences=true` is explicitly supplied and the root-declared source exists. An unset or explicit `false` value selects package references in every configuration, including Debug; Release and configuration-less evaluation therefore remain package-safe. Every source-owned NuGet dependency version used by a Hexalith repository must be declared in `references/Hexalith.Builds/Props/Directory.Packages.props`; consuming `Directory.Packages.props` files import that catalog and declare no local `PackageVersion`, version override, or fallback version property.
R8 (parent R22 / FR22): Commands used to restore, build, test, pack, and run semantic-release must assert package-reference mode and avoid packaging submodule projects.
R9 (parent R23 / FR25): EventStore workflows must use shared Hexalith.Builds security gates through `@main`, keep third-party actions SHA-pinned through shared workflows, and define NuGet package publish scope in `tools/release-packages.json`.
R10 (parent R32 / FR32): Runtime topology remediation must make the AppHost-loaded DAPR pub/sub, ACL, and key-prefix posture match the posture asserted by tests and production deploy templates.
R11 (parent R34 / FR34): Delivery, admin, and deployment remediation must document at-least-once unordered delivery; add poison/dead-letter handling; bound in-memory deduplication; normalize admin claims; audit every state-mutating admin action; enforce the deferred Admin UI and endpoint rules in NFR15; provide the typed Admin boundary and consolidated FrontComposer/Fluent UI shell with required evidence, governance, and accessibility; add OpenBao-backed DAPR secret-store configuration for production operational and application secrets; require application retrieval through the DAPR Secrets API; restrict Kubernetes Secrets to documented bootstrap credentials when no approved mounted or projected credential mechanism is available, plus the separately approved FR37 Dapr/Kubernetes payload-KEK profile; the latter permits only operator-owned versioned crypto-key Secrets consumed by the scoped Dapr cryptography component and grants no application-secret retrieval exception; add readiness/app-health checks; apply the declared DAPR resiliency policies; require immutable image identity; and restore IntegrationTests CI coverage such that the lane runs on every push to `main` and asserts persisted state for at least the FR23, FR27, and FR30 paths.
R12 (parent R36 / FR36): Before a consuming module deletes local projection/query infrastructure, five independent outcomes must pass: EventStore source/package capability availability, deployed-runtime evidence validation, `release-available`, `production-promoted`, and per-consumer removal authorization. EventStore must produce an EventStore-owner-reviewed parity packet proving every required source/package capability through production paths and binding an exact runtime SHA. Story 3.15 must separately validate that deployed runtime through three packet-bound receipts. Release availability requires its own authenticated release-owner authority; production promotion requires a distinct authenticated deployment-owner authority for the same immutable subject and deployment profile. Evidence-candidate publication and evidence validation grant neither later authority. The consumer-removal manifest must enumerate every root-declared or Phase-4-referenced consumer, whether or not removal is proposed; a new consumer or removal proposal must register before code changes. Per-consumer removal requires an authenticated immutable consumer-owner receipt binding the consumer repository and commit, the applicable-mode matrix, the exact removal-subject digest, the role-registry identity, a `consumer-removal-authorized` outcome, issuance time, validity or expiry, and invalidation on any bound identity change or expiry. A manifest entry may be `N/A` only when no removal is proposed, a bound consumer diff proves no removal, and both the consumer owner and validator attest that fact; a removal proposal, missing entry, or unknown state never qualifies. The consumer's checked-out EventStore SHA and deployment profile must match the production-promoted authority. Missing or invalid consumer authority always prohibits removal even when platform capability, release, and promotion authority pass.
R13 (parent R38 / NFR1): Security must fail closed for public, internal, domain-service, projection-notification, and admin surfaces; no endpoint may rely only on network posture or caller-supplied admin flags. The only anonymous exceptions are the health/liveness/readiness probe endpoints (`/health`, `/alive`, `/ready`), which are explicitly pinned `AllowAnonymous` and support-safe (AD-16), and, on interactive UI hosts only, an enumerated set of static framework assets and authentication-protocol callback endpoints that carry no tenant, operational, or user data, each explicitly pinned `AllowAnonymous`, support-safe, and enumerated by endpoint-metadata tests (AD-16); the fail-closed default is never weakened to reach either exception.
R14 (parent R39 / NFR2): Tenant isolation must be preserved across state keys, actor IDs, topics, admin queries, generated REST APIs, SignalR groups, and deployment configuration. Every tenant-scoped request and `eventstore:tenant` grant must resolve exactly one explicit tenant through the shared canonicalizer, which performs invariant lowercase case normalization before comparison and authorization, then validates the 1-64-character grammar `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Mixed-case input is accepted only when this normalization yields the same single grammar-valid and authorized tenant. Missing, duplicate, conflicting-after-normalization, grammar-invalid, unauthorized, and reserved `system` tenant values must be rejected before routing, state access, status lookup, or resource-existence disclosure. Whitespace or other characters are not trimmed or repaired. Tenant provisioning must reject the reserved name `system` after normalization. Platform-wide operations use a distinct authenticated platform-operation scope; they must not synthesize a tenant.
R15 (parent R43 / NFR6): Event delivery is at least once and unordered. Within its subscription, an external CloudEvents subscriber must deduplicate on the received `(source, id)` pair. The publisher sets `id` to the persisted event `MessageId`. The EventStore subscriber processor must deduplicate on that persisted `MessageId` within its subscription scope. Use `SequenceNumber` for ordering only where the addressed aggregate's domain semantics define it. Safety against duplicate and out-of-order delivery must be enforced and proven through the production projection dispatcher, handler, persistence, marker, and checkpoint path rather than only aggregate replay or transport-level tests.
R16 (parent R46 / NFR9): Release behavior must be reproducible and independent of local submodule checkout state; Release builds must use package references for external Hexalith libraries unless intentionally overridden.
R17 (parent R47 / NFR10): CI/CD must separate deterministic release-gate tests from live-sidecar/integration tests while preserving live-sidecar coverage in a dedicated lane.
R18 (parent R48 / NFR11): Package publishing must be manifest-driven and must not publish submodule packages or packages outside the EventStore release inventory.
R19 (parent R49 / NFR12): Backward compatibility is inventory-backed across all released public surfaces: .NET source and binary APIs and abstractions; generator attributes, diagnostics, generated source, OpenAPI, REST routes, status and metadata headers, and Problem Details codes; gateway and domain-service endpoints; event, command, query, and result envelopes and serialization formats; DAPR methods, topics, and CloudEvent wire contracts; and NuGet package identities, assets, dependencies, and target-framework compatibility. Additive changes require compatible baseline evidence; deprecations require a documented replacement and migration path; removals or incompatible source, binary, route, wire, serialization, or package changes require an approved breaking-change proposal and SemVer-major release. Release must fail unless API and wire baselines plus representative package-only consumers pass against the manifest-governed inventory. The SignalR signal-only contract, existing generic gateway APIs, and FR37 read formats remain protected members of this larger set rather than its boundary.
R20 (parent R52 / NFR15): Admin must hide restore and import actions, including forms, file pickers and command-palette entries. Backup and compaction routes may show only read-only history or tracking with “Unavailable in this release.” For other deferred capabilities, hide actions without useful tracking context. Where tracking is visible, the action must be disabled or absent. On a retained deferred endpoint, authentication, tenant authorization and bounded request validation precede capability disclosure. Failures return their ordinary safe responses. Only a request that passes all three checks receives typed HTTP `501 Not Implemented` with the safe reason, message, correlation and tracking context. No deferred request invokes a downstream operation, admits a mutation audit, creates a job or changes state.
R21 (parent R53 / NFR16): Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.
R22 (parent R54 / NFR17): Operational hardening must use the canonical DAPR `openbao` component for production operational and application secrets. Dependent DAPR components must use `secretKeyRef` with `auth.secretStore: openbao`; application code must use the DAPR Secrets API; and per-application access must be default-deny. OpenBao bootstrap credentials are platform inputs and may use Kubernetes Secrets only when no approved mounted or projected mechanism is available. A separately approved FR37 payload-protection profile may use dedicated, versioned Kubernetes Secrets through crypto.dapr.kubernetes.secrets/v1 for software KEK custody. Application code accesses cryptographic operations through Dapr and never retrieves those private keys. This exception does not move ordinary operational/application secrets, tokens or unrelated internal-proof keys out of OpenBao. Operational hardening must also support DAPR app-health checks and readiness-tagged health checks; the resiliency policy set defined in `deploy/dapr/resiliency.yaml` - retries `defaultRetry`, `pubsubRetryOutbound`, `pubsubRetryInbound`; timeouts `daprSidecar`, `pubsubTimeout`, `subscriberTimeout`; circuit breakers `defaultBreaker`, `pubsubBreaker` - applied to the `eventstore` app and the `pubsub` and `statestore` components; immutable image tags; and documented crypto-shred boundaries.

## Done when

- The mapped requirements and each executable story acceptance criterion in the source epic are satisfied under the existing verification and approval rules.

## References

- Parent — _bmad-output/initiative-eventstore/initiative-eventstore.md
- Accepted planning scope — _bmad-output/initiative-eventstore/archive-v6/epics.md, Epic 3

## Notes

- Retrospective: [epic-maintainers-can-release-reproducible-verifiable-artifacts-retrospective.md](epic-maintainers-can-release-reproducible-verifiable-artifacts-retrospective.md).
