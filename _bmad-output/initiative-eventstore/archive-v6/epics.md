---
stepsCompleted:
  - step-01-validate-prerequisites
  - step-02-design-epics
  - step-03-create-stories
  - step-04-final-validation
inputDocuments:
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29-artifact-reconciliation.md
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29.md
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-09-readiness-recovery.md
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-08.md
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-story-4-16-atomic-conflicting-writes.md
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-10-21.md
  - _bmad-output/planning-artifacts/prd.md
  - _bmad-output/planning-artifacts/architecture.md
  - _bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/DESIGN.md
  - _bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/EXPERIENCE.md
  - _bmad-output/planning-artifacts/ux.md
inputDocumentDigests:
  _bmad-output/planning-artifacts/prd.md: b99effdb414209da373433d9b4d2075072ca950e89534b22b81155236f650662
  _bmad-output/planning-artifacts/architecture.md: 7e3dbc7bd335034bd9b98cadfed8b14650b7d811321b326b8f32e1b280960d51
  _bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/DESIGN.md: 76be269737ddacb5d5680862590893cd4e69d469222fd1eba554aa4084339a4f
  _bmad-output/planning-artifacts/ux-designs/ux-eventstore-2026-07-05/EXPERIENCE.md: 06de15b349224772146fa279f9a61ca6c0fffe9d17774588cedd330690042eb6
  _bmad-output/planning-artifacts/ux.md: 2927f97d4fe7262ec5886084a974d9d5c21240560e6563ab84f84b90e4dd670a
---

# eventstore - Epic Breakdown

**Evidence policy (2026-10-23).** Per the [evidence-storage simplification spec](../implementation-artifacts/spec-evidence-storage-simplification.md) and architecture AD-12, any acceptance criterion or task below that names a committed record under `_bmad-output/**/evidence/` or a tool that spec deleted is satisfied by the owning story or spec Verification section (commands run, pass/fail counts, commit SHA, CI run link) plus its CI run, and the owning story re-specifies any deleted validator when it is scheduled.

**Governance policy (2026-11-29).** Per the approved [Phase 4 governance simplification proposal](sprint-change-proposal-2026-11-29.md) and [cleanup spec](../implementation-artifacts/spec-phase-4-governance-simplification.md), custom Phase 4 seal machinery (`phase-4-*.yml` seal workflows, per-story Python completion adapters, `phase-4-gate-risk-matrix.json`, `owner-role-registry.json`, JSON issue-comment approvals, whole-tree subject hashing, and the 24-hour post-push cooldown) and **Epic 9 (Stories 9.2–9.5)** are retired by supersession. Open stories across Epics 2–8 retain 100% of their product, runtime, and test acceptance criteria and close via **standard GitHub pull requests, required green CI checks on the exact commit SHA, and explicit maintainer PR approval/merge** (peer review via GitHub once ≥2 human maintainers exist), with verification commands, pass/fail counts, commit SHA, and CI run links recorded in the owning story spec.

**Approved McpCli course correction (2026-09-27).** Stories 5.4 and 7.5 retain their Admin CLI security and typed-client evidence as compatibility requirements. `Hexalith.EventStore.Admin.Cli` and `.Admin.Mcp` are obsolete migration sources. McpCli Epic 5 inventories stream, subscription, cluster, and destructive operations and requires an approved generic admin contract, authorization, and parity proof before removal.


## Overview

The [20 November audit course correction](sprint-change-proposal-2026-11-20.md) gives the delivery order for Stories 5.15, 2.18, 2.19 and 7.23 and the audit acceptance cases added to Stories 5.9, 7.1, 7.13 and 9.2.

This document provides the complete epic and story breakdown for eventstore, decomposing the requirements from the PRD, UX Design if it exists, and Architecture requirements into implementable stories.

The [21 November course correction](sprint-change-proposal-2026-11-21.md) records the current input digests and outstanding decisions for Story 9.3. The five digests in the frontmatter identify the previous planning inputs. OR14 governs their renewal after architecture review and owner ratification (Story 9.3 and custom `G-BASELINE` tooling were retired on 2026-11-29 per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md)).

## Requirements Inventory

### Functional Requirements

FR1: Domain modules built on Hexalith.EventStore must be domain-centric, containing domain code such as aggregates, commands, events, projections, query handlers, validators, and contracts, while platform boilerplate is supplied by EventStore libraries.

FR2: The platform must provide a domain-service SDK with `AddEventStoreDomainService`, `UseEventStoreDomainService`, and `MapEventStoreDomainService` so a domain service host can be reduced to the canonical SDK host shape.

FR3: The domain-service SDK must expose the canonical DAPR-facing endpoints `/process`, `/replay-state`, `/query`, `/project`, and `/admin/operational-index-metadata`.

FR4: The platform must provide a domain query-handler seam using `IDomainQueryHandler`, discovery, dispatch, operational metadata reporting, gateway-side query-type capture, handler-aware routing to domain `/query` endpoints, and end-to-end `QueryResponseMetadata` propagation for freshness, projection version, ETag, served-at, degraded/warning state, and paging evidence, carrying an explicit query-response provenance classification (projection-backed, handler-computed, or unknown) that governs whether that evidence is projection-backed. Projection-backed responses must additionally preserve a lossless lifecycle representation or owner-approved mapping for `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly`; consumers must not infer lifecycle from ETags or claim projection-confirmed success without projection-backed provenance.

FR5: The platform must provide generic persisted read-model lifecycle and write contracts with ETag-aware reads/writes, coordinated read-model and sequence/checkpoint erasure, and detail/index batch writes, or an equivalent approved by the architecture owner and recorded in `architecture.md`. Batch behavior must define partial-failure recovery, idempotency, ordering, flush completion, optimistic concurrency, DAPR behavior, and deterministic in-memory testing semantics.

FR6: The platform must provide a reusable DataProtection-backed query cursor codec with scope validation, payload limits, tamper/key-rotation handling, and caller-supplied purpose isolation.

FR7: The platform must provide an asynchronous, cancellation-aware projection-handler seam supporting multiple named projections per domain and coordinated detail/index persistence, plus a generic domain-event subscription/consumer pipeline with deduplication and endpoint mapping. Projection delivery must tolerate duplicate and out-of-order events through the actual handler path, and full rebuilds must remain correct across paging boundaries.

FR8: The platform must provide Aspire, telemetry, and health-check extensions for domain modules, including `AddEventStoreDomainModule`, convention telemetry, and DAPR state-store health checks.

FR9: The Sample domain and Tenants domain must adopt platform SDK seams so duplicated request routers, projection actors, cursor codecs, state-store plumbing, telemetry, health checks, and per-domain Aspire wiring are removed or reduced to domain-specific logic.

FR10: The EventStore package set must include the domain-service and service-default packages as publishable packages, and release packaging must publish only the manifest-governed EventStore package set.

FR11: The platform must provide a REST API source-generator contract seam with `ICommandContract`, `IQueryContract`, optional `RestRouteAttribute`, and assembly-level `RestApiAttribute`.

FR12: The REST API generator must discover command and query contracts and emit typed, OpenAPI-visible controllers that delegate to `IEventStoreGatewayClient` and forward canonical query metadata headers when the gateway supplies them. Every generated controller must enforce the canonical tenant boundary in NFR2 before routing or state access. The generator test suite must cover discovery, routing conventions, diagnostics, generated output, query metadata headers, `304`, safe problem-detail behavior, and compiled-controller tenant negatives. An accepted generated command must emit an absolute command-status `Location` when the configured gateway base is valid and the response supplies a `MessageId` valid for the endpoint’s declared contract version. The gateway base and that identifier determine the URI. Use the endpoint's declaration and ignore caller-supplied versions. After acceptance, return HTTP 202 with `Retry-After: 1`. Omit `Location` if the gateway base or declared version is unusable, or if the response lacks a version-valid `MessageId`. Never substitute `CorrelationId` or emit a relative or dangling URI.

FR13: Generated REST controllers must live in dedicated external-facing API hosts, not interactive UI hosts; interactive UI hosts must consume EventStore client libraries directly.

FR14: The Sample proof must introduce a contracts-only Sample contracts library and an external Sample API host, move shared contracts there, and prove generated query and command controllers through that external API host.

FR15: The Tenants proof must move generated Tenants controllers to an external Tenants API host, while Tenants UI consumes client libraries and no longer hosts hand-written per-message controllers; any Tenants freshness, projection-version, ETag, or paging evidence shown by generated APIs or UI must come from the platform query metadata path. Platform-wide Tenants operations must use a distinct authenticated platform-operation scope and must not invent or route through a synthetic `system` tenant.

FR16: The projection-changed transport must add an additive metadata-rich detail path with optional group scope, bounded metadata per NFR5, scoped SignalR groups, and preserved signal-only compatibility. A DAPR notification path is required only where a subscriber cannot hold a SignalR connection; where no such subscriber exists, the requirement is met by the SignalR path alone.

FR17: Live DAPR sidecar tests must be tagged and removed from the per-push release gate, then run in a dedicated integration workflow with sidecar warm-up and readiness retry.

FR18: `DaprETagService` must allow an overridable actor request timeout while preserving the production default.

FR19: Root-declared Git submodules must live under `references/`, and solution, project, documentation, Aspire metadata, and LLM instruction paths must resolve through the `references/` layout.

FR20: The Aspire Keycloak resource must be named `security` while preserving Keycloak as the implementation technology and updating fixtures/resource lookups accordingly.

FR21: Cross-repo Hexalith library dependencies use source project references only when `UseHexalithProjectReferences=true` is explicitly supplied and the root-declared source exists. An unset or explicit `false` value selects package references in every configuration, including Debug; Release and configuration-less evaluation therefore remain package-safe. Every source-owned NuGet dependency version used by a Hexalith repository must be declared in `references/Hexalith.Builds/Props/Directory.Packages.props`; consuming `Directory.Packages.props` files import that catalog and declare no local `PackageVersion`, version override, or fallback version property.

FR22: Commands used to restore, build, test, pack, and run semantic-release must assert package-reference mode and avoid packaging submodule projects.

FR23: Persisted events must receive non-zero, actor-allocated global positions; CloudEvent IDs must use the event `MessageId`; duplicate command replies must preserve the original command result fields.

FR24: The global-position allocation strategy must be renegotiated toward sharding per tenant or domain, and the frozen global-ordering spec must be updated before implementation.

FR25: EventStore workflows must use shared Hexalith.Builds security gates through `@main`, keep third-party actions SHA-pinned through shared workflows, and define NuGet package publish scope in `tools/release-packages.json`.

FR26: Phase 0 architecture remediation must close immediate safe fixes: clear staged state on infrastructure failure; protect anonymous admin endpoints; apply tenant filtering consistently across the affected Admin endpoints and enforce safe-query behavior; reject representative admin JSON write/sandbox bodies over `1_048_576` bytes and `AdminBackupsController.ImportStream` bodies over `10 * 1024 * 1024` bytes before any upstream invocation; strip committed admin secrets; enforce production auth guards; gate admin Swagger; require destructive CLI confirmation; use ULID-safe admin correlation middleware; and correct stale test-baseline documentation.

FR27: Pipeline and idempotency correctness remediation must use exact command identity for resume; provide an EventStore-owned, tenant-scoped durable admission contract accepting only a trusted, versioned canonical-intent descriptor and fixed retention tier; reject live conflicting intent and return non-retryable `idempotency_key_expired` for any expired-key reuse before aggregate, domain, or external execution; separate replay-result retention from metadata-only consumed-key evidence; and never convert consumed, unavailable, corrupt, or unsafe legacy state into a fresh miss. Command status/archive identity, transient retryability, and tenant-before-state validation remain required.

FR28: Trust-boundary remediation must require app-layer credentials for internal, domain-service, projection-notification, and admin-computation endpoints, and must remove trust in wire-asserted administrator flags.

FR29: Replay and dispatch remediation must make event apply-method resolution boundary-safe and ambiguity-detecting, and must use one shared `JsonSerializerOptions` path for command, rehydrate, project, and pub/sub payload serialization.

FR30: Crash recovery remediation must detect events committed but not published and complete their publication, drain them, or recover them without requiring resubmission with the same correlation ID.

FR31: Append durability remediation must start with a live-sidecar two-writer race test and DAPR conflict-exception spike before choosing an optimistic-concurrency fencing design.

FR32: Runtime topology remediation must make the AppHost-loaded DAPR pub/sub, ACL, and key-prefix posture match the posture asserted by tests and production deploy templates.

FR33: Cost and evolution remediation must introduce folded snapshots, reduce projection replay cost so that replaying an already-current projection performs zero event reads, add projection sequence guards, support event schema versioning and upcasting, and expose cancellation tokens on published processing, query and projection interfaces. Validate event metadata before staging a new write or applying a stored event. New writes require a ULID `MessageId`. Stored-event reads also accept a historical hyphenated GUID `MessageId`. Replaying a version-1 event with that identifier must preserve its identity and stored bytes. Both reads and writes enforce the AD-32 trace grammar for `CorrelationId` and `CausationId` and the declared rules for the remaining identity fields and sequence number.

FR34: Delivery, admin, and deployment remediation must document at-least-once unordered delivery; add poison/dead-letter handling; bound in-memory deduplication; normalize admin claims; audit every state-mutating admin action; enforce the deferred Admin UI and endpoint rules in NFR15; provide the typed Admin boundary and consolidated FrontComposer/Fluent UI shell with required evidence, governance, and accessibility; add OpenBao-backed DAPR secret-store configuration for production operational and application secrets; require application retrieval through the DAPR Secrets API; restrict Kubernetes Secrets to documented bootstrap credentials when no approved mounted or projected credential mechanism is available, plus the separately approved FR37 Dapr/Kubernetes payload-KEK profile; the latter permits only operator-owned versioned crypto-key Secrets consumed by the scoped Dapr cryptography component and grants no application-secret retrieval exception; add readiness/app-health checks; apply the declared DAPR resiliency policies; require immutable image identity; and restore IntegrationTests CI coverage such that the lane runs on every push to `main` and asserts persisted state for at least the FR23, FR27, and FR30 paths.

FR35: Backlog capabilities must be tracked for GDPR aggregate erasure/tombstoning, Admin interactive OIDC login, an aggregate test kit, and REST generator hardening.

FR36: Before a consuming module deletes local projection/query infrastructure, five independent outcomes must pass: EventStore source/package capability availability, deployed-runtime evidence validation, `release-available`, `production-promoted`, and per-consumer removal authorization. EventStore must produce an EventStore-owner-reviewed parity packet proving every required source/package capability through production paths and binding an exact runtime SHA. Story 3.15 must separately validate that deployed runtime through three packet-bound receipts. Release availability requires its own authenticated release-owner authority; production promotion requires a distinct authenticated deployment-owner authority for the same immutable subject and deployment profile. Evidence-candidate publication and evidence validation grant neither later authority. The consumer-removal manifest must enumerate every root-declared or Phase-4-referenced consumer, whether or not removal is proposed; a new consumer or removal proposal must register before code changes. Per-consumer removal requires an authenticated immutable consumer-owner receipt binding the consumer repository and commit, the applicable-mode matrix, the exact removal-subject digest, the role-registry identity, a `consumer-removal-authorized` outcome, issuance time, validity or expiry, and invalidation on any bound identity change or expiry. A manifest entry may be `N/A` only when no removal is proposed, a bound consumer diff proves no removal, and both the consumer owner and validator attest that fact; a removal proposal, missing entry, or unknown state never qualifies. The consumer's checked-out EventStore SHA and deployment profile must match the production-promoted authority. Missing or invalid consumer authority always prohibits removal even when platform capability, release, and promotion authority pass.

FR37: EventStore must provide an optional shared payload-protection engine package built on `IEventPayloadProtectionService` and the existing provider-neutral metadata, outcome, workflow, and redaction contracts. The engine must implement the approved `pdenc-v2` format and byte-stable authenticated-data contract, preserve `json+pdenc-v1`, `json-redacted`, legacy-unprotected, and snapshot read compatibility, expose `IPersonalDataPolicy` and `IErasureStateProvider` extension seams, supply reusable key-lifecycle and resilience mechanics behind shared contracts, include at least one integration-proven production backend accessed through a suitable Dapr cryptography component; any operation unavailable through Dapr requires a documented, narrowly scoped architecture exception under PRD §8.4 while preserving the approved durable formats, custody, typed failure, and rollback contracts, and produce EventStore-owner plus Parties dual-provider parity and rollback evidence before G5 is available.

### NonFunctional Requirements

NFR1: Security must fail closed for public, internal, domain-service, projection-notification, and admin surfaces; no endpoint may rely only on network posture or caller-supplied admin flags. The only anonymous exceptions are the health/liveness/readiness probe endpoints (`/health`, `/alive`, `/ready`), which are explicitly pinned `AllowAnonymous` and support-safe (AD-16), and, on interactive UI hosts only, an enumerated set of static framework assets and authentication-protocol callback endpoints that carry no tenant, operational, or user data, each explicitly pinned `AllowAnonymous`, support-safe, and enumerated by endpoint-metadata tests (AD-16); the fail-closed default is never weakened to reach either exception.

NFR2: Tenant isolation must be preserved across state keys, actor IDs, topics, admin queries, generated REST APIs, SignalR groups, and deployment configuration. Every tenant-scoped request and `eventstore:tenant` grant must resolve exactly one explicit tenant through the shared canonicalizer, which performs invariant lowercase case normalization before comparison and authorization, then validates the 1-64-character grammar `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Mixed-case input is accepted only when this normalization yields the same single grammar-valid and authorized tenant. Missing, duplicate, conflicting-after-normalization, grammar-invalid, unauthorized, and reserved `system` tenant values must be rejected before routing, state access, status lookup, or resource-existence disclosure. Whitespace or other characters are not trimmed or repaired. Tenant provisioning must reject the reserved name `system` after normalization. Platform-wide operations use a distinct authenticated platform-operation scope; they must not synthesize a tenant.

NFR3: Authentication must fail closed on signing-key posture in every externally reachable or JWT-binding host, including the EventStore gateway, Admin Server Host, Sample API, Tenants API, generated-host fixtures, and every future host that binds the platform JWT capability. Each host must consume the same shared, versioned JWT contract and expose evidence of its contract fingerprint; a hand-written subset is nonconforming. Production must always reject symmetric-key mode, including when `AllowInsecureSymmetricKey` is enabled; the break-glass option admits symmetric mode only in environments that are neither Development nor Production. Authority/OIDC discovery must require HTTPS metadata outside Development. `AllowedAlgorithms` must be a nonempty, explicitly configured allowlist with no implicit default: asymmetric mode accepts only the approved RS256/RS384/RS512, PS256/PS384/PS512, and ES256/ES384/ES512 set, and Development or break-glass symmetric mode accepts only HS256. Issuer, audience, signature, and lifetime validation remain mandatory in every mode, with clock skew fixed at 60 seconds. Role and tenant validation also remain mandatory in every mode and are owned by NFR1 and NFR2. Story 5.3 evidence alone covers only its bound hosts and cannot establish Tenants, generated-host, or future-host conformance.

NFR4: No committed configuration, including clearly named Development configuration, may contain a forgeable administrator signing key, username, password, credential, bearer token, decoded JWT payload, or other operational secret. Development and test credentials are injected only through this closed list of channels - .NET user-secrets, environment variables, runtime-generated test fixtures, and the Aspire AppHost parameter/secret mechanism - and cannot be loaded as a non-Development fallback. Adding a channel to this list requires a proposal.

NFR5: SignalR detail metadata must remain bounded and metadata-only: at most 16 entries and 2048 total UTF-8 bytes, as configured by `ProjectionChangeNotifierOptions.DefaultMaxDetailMetadataEntries` and `DefaultMaxDetailMetadataBytes`. The metadata dictionary is deliberately opaque and carries no allow-listed key set, so boundedness is enforced by entry count and byte size only. Framework logs must not expose metadata values above Debug level.

NFR6: Event delivery is at least once and unordered. Within its subscription, an external CloudEvents subscriber must deduplicate on the received `(source, id)` pair. The publisher sets `id` to the persisted event `MessageId`. The EventStore subscriber processor must deduplicate on that persisted `MessageId` within its subscription scope. Use `SequenceNumber` for ordering only where the addressed aggregate's domain semantics define it. Safety against duplicate and out-of-order delivery must be enforced and proven through the production projection dispatcher, handler, persistence, marker, and checkpoint path rather than only aggregate replay or transport-level tests.

NFR7: Event persistence and command processing must prevent silent data loss across five classes: (a) staged-state flush loss; (b) stale pipeline records; (c) append races; (d) committed-but-unpublished events; and (e) duplicate side effects across reservation, admission fencing, execution, recovery, expiry, compaction, restart, and concurrent hosts. A consumed idempotency key must never admit fresh execution when its replay result expires or its stored state becomes unreadable. A loss class is delivered only when an implemented guard or recovery prevents the loss within the supported operating envelope and production-path evidence proves that the guard or recovery prevents the loss. An out-of-scope declaration, deferral record, or test that merely observes the loss never satisfies NFR7 or SM11. The Story 4.11 current fence is an internal admission capability and must never be presented as class (c) provider-level append fencing or write-once storage.

NFR8: Snapshot and projection behavior must have a bounded cost model as streams grow. The snapshot specification at `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` was re-attested by Jérôme Piquot (`jpiquot`), as `architecture_owner` and `eventstore_owner`, on 2026-10-08 after review patch P-D1 and the inventory refresh at inspected baseline `7d76df4981fb070c4d84d817bf6fc800f27d0adb`. That explicit approval binds normative SHA-256 `a4ca9686628b284fb74da931e8cfb1466e80de45fd3d4e89a3c62358a4498ca5` and `MaxSnapshotEnvelopeOverheadBytes` = **4096**, completes Story 6.1's specification gate, and authorizes Story 6.2 within the approved scope. Story 6.2 completed the folded-snapshot implementation. For projections, the owner approved `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` on 2026-10-15. Its W0–W6 workload and page-size bounds, pass conditions and validation commands govern Story 6.4. Story 6.4 is in progress. Runtime NFR8 acceptance requires current-candidate qualification and the applicable assurance controls. Snapshot and projection behavior must also avoid unnecessary full-stream replay when projections are already current, and must expose projection freshness/version evidence through platform query metadata when callers depend on lifecycle decisions; freshness/version evidence is authoritative only for query responses whose route provenance is projection-backed, and handler-computed or unknown-provenance responses must not be presented as authoritative lifecycle evidence. Paged rebuild output must equal canonical aggregate replay and must never overwrite a complete live model with page-only state.

NFR9: Release behavior must be reproducible and independent of local submodule checkout state; Release builds must use package references for external Hexalith libraries unless intentionally overridden.

NFR10: CI/CD must separate deterministic release-gate tests from live-sidecar/integration tests while preserving live-sidecar coverage in a dedicated lane.

NFR11: Package publishing must be manifest-driven and must not publish submodule packages or packages outside the EventStore release inventory.

NFR12: Backward compatibility is inventory-backed across all released public surfaces: .NET source and binary APIs and abstractions; generator attributes, diagnostics, generated source, OpenAPI, REST routes, status and metadata headers, and Problem Details codes; gateway and domain-service endpoints; event, command, query, and result envelopes and serialization formats; DAPR methods, topics, and CloudEvent wire contracts; and NuGet package identities, assets, dependencies, and target-framework compatibility. Additive changes require compatible baseline evidence; deprecations require a documented replacement and migration path; removals or incompatible source, binary, route, wire, serialization, or package changes require an approved breaking-change proposal and SemVer-major release. Release must fail unless API and wire baselines plus representative package-only consumers pass against the manifest-governed inventory. The SignalR signal-only contract, existing generic gateway APIs, and FR37 read formats remain protected members of this larger set rather than its boundary.

NFR13: Generated code and source-generator packages must build cleanly under warnings-as-errors and must follow EventStore code style, nullable, ULID, and `ConfigureAwait(false)` rules.

NFR14: Interactive UI hosts must not expose generated or hand-written per-message MVC command/query controllers; UI command/query flows consume client libraries.

NFR15: Admin must hide restore and import actions, including forms, file pickers and command-palette entries. Backup and compaction routes may show only read-only history or tracking with “Unavailable in this release.” For other deferred capabilities, hide actions without useful tracking context. Where tracking is visible, the action must be disabled or absent. On a retained deferred endpoint, authentication, tenant authorization and bounded request validation precede capability disclosure. Failures return their ordinary safe responses. Only a request that passes all three checks receives typed HTTP `501 Not Implemented` with the safe reason, message, correlation and tracking context. No deferred request invokes a downstream operation, admits a mutation audit, creates a job or changes state.

NFR16: Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.

NFR17: Operational hardening must use the canonical DAPR `openbao` component for production operational and application secrets. Dependent DAPR components must use `secretKeyRef` with `auth.secretStore: openbao`; application code must use the DAPR Secrets API; and per-application access must be default-deny. OpenBao bootstrap credentials are platform inputs and may use Kubernetes Secrets only when no approved mounted or projected mechanism is available. A separately approved FR37 payload-protection profile may use dedicated, versioned Kubernetes Secrets through crypto.dapr.kubernetes.secrets/v1 for software KEK custody. Application code accesses cryptographic operations through Dapr and never retrieves those private keys. This exception does not move ordinary operational/application secrets, tokens or unrelated internal-proof keys out of OpenBao. Operational hardening must also support DAPR app-health checks and readiness-tagged health checks; the resiliency policy set defined in `deploy/dapr/resiliency.yaml` - retries `defaultRetry`, `pubsubRetryOutbound`, `pubsubRetryInbound`; timeouts `daprSidecar`, `pubsubTimeout`, `subscriberTimeout`; circuit breakers `defaultBreaker`, `pubsubBreaker` - applied to the `eventstore` app and the `pubsub` and `statestore` components; immutable image tags; and documented crypto-shred boundaries.

NFR18: Native AOT and IL trimming remain outside the release targets while runtime conventions depend on reflection. Release packages must document that limit. Story 6.7 owns the published [posture reference](../../docs/reference/aot-and-trimming-posture.md) and the guard against incompatible package claims. OR6 tracks owner review of the current page.

NFR19: Payload protection must fail closed and preserve byte-stable, versioned cryptographic semantics. Deleted, missing, denied, unavailable, malformed, tampered, and opaque states must remain bounded typed outcomes. Key material must be zeroed as soon as it is no longer needed and before its buffer leaves the scope that decrypted or derived it, proven by a test that inspects the buffer after disposal; caches must be invalidated on lifecycle changes; development-only backends must not start as production proof; and rollout, historical reads, downgrade, and rollback after writing the newest format must be integration-tested.

### Additional Requirements

- Apply PRD §8.4 to every EventStore runtime infrastructure operation: qualified Dapr API/component first, evidence-backed exact-operation/path exception only after architecture-owner decision, unknown suitability unresolved, and no direct-provider fallback after Dapr failure. Story 3.17 owns final inventory/guard; 2.13 owns notification qualification; 8.12 owns qualification of the selected Dapr/Kubernetes successor under its exact approved supplement; 8.6 retains the separately approved Azure exception and incomplete/deferred conformance. Actor ownership, 6.6’s stricter prohibition, credentials/scopes, tenant isolation, compatibility, and readiness gates remain unchanged.

- This is a brownfield architecture; no starter-template or greenfield scaffold is specified. Stories must evolve the existing structural seed and `src/Hexalith.EventStore.Admin.UI` rather than create parallel platform or UI hosts.
- Preserve CQRS, DDD, and event sourcing on DAPR state, actors, pub/sub, and service invocation, with Aspire as the local orchestration and deployable-topology seed.
- Apply the OQ8 authority order to Stories 4.9-4.15: the approved 2026-07-20 sprint change and OQ8 design version 1.0.0 (SHA-256 `1a55b0302e91233e12db91e6e245f0a22d6bf13fcf6cdf5ee0cbe5759f08dcd8`) override historical FR27/NFR7/NFR16 text.
- Apply the 2026-08-16 deployed-runtime parity correction atomically: Story 3.13 is the rejected, non-authorizing `v3.94.1` disposition; Story 3.14 owns a separately authorized corrective release; Story 3.15 owns positive exact-lineage parity closure; Epic 3 stays open until that closure.
- Keep domain modules limited to domain behavior and contracts; reusable hosting, DAPR endpoints, query/projection dispatch, persistence, cursor, telemetry, health, and Aspire concerns remain in EventStore platform libraries.
- Make the EventStore gateway the policy boundary for all external command/query entry points; generated APIs, UI, Admin, and domain services must not bypass it to call handlers, actors, state stores, projections, or DAPR endpoints directly.
- Keep generated controllers in dedicated external API hosts and interactive UI hosts as typed-client consumers; generated or hand-written per-message MVC command/query controllers are forbidden in interactive UI hosts.
- Run trusted canonical-intent admission after authentication, current authorization, and canonical validation but before `AggregateActor`; only the current non-zero fence may cross a side-effect boundary or finalize a terminal result.
- Keep `AggregateActor` as the sole event-append path and durable event-mutation coordinator. Domain processors return `DomainResult` and never write EventStore state directly.
- Preserve stable event identity: aggregate sequence is gapless per aggregate, `GlobalPosition` is non-zero, CloudEvent `id` is the persisted `MessageId`, and duplicate command replies preserve the original result.
- Use platform-owned read-model lifecycle and write contracts. Read-model/checkpoint erasure is one logical scoped operation, and detail/index batch semantics must define atomicity, partial-failure recovery, idempotency, ordering, flush completion, optimistic concurrency, and equivalent DAPR/in-memory behavior.
- Protect query cursors with `IQueryCursorCodec` and `QueryCursorScope`; cursors are opaque, bounded, DataProtection-backed, scope-validated, purpose-isolated, and fail safely on malformed, tampered, rotated-key, wrong-scope, or wrong-query-type inputs.
- Treat DAPR pub/sub and projection notifications as at-least-once, unordered freshness signals. Deduplicate on `MessageId`; scope sequence guards by tenant/domain/aggregate/projection; do not turn SignalR, `202`, or command acceptance into projection-confirmed success.
- Change AppHost resources, DAPR component/configuration YAML, app IDs, ACLs, scopes, topics, resiliency, placement/scheduler arguments, publish targets, and topology tests as one coherent slice.
- Require application-layer credentials and tenant authorization before any public, internal, domain-service, projection-notification, or admin-computation endpoint discloses data; infrastructure scoping and caller-supplied admin flags are insufficient.
- Keep `/health`, `/alive`, and `/ready` as the only explicit anonymous endpoints. Mark them `AllowAnonymous`, keep responses support-safe, and prove the same host still denies an unauthenticated representative protected endpoint.
- Carry query evidence through the canonical `QueryResponseMetadata` chain. Producer metadata owns freshness, projection version, paging, degraded state, and warnings; the gateway owns the HTTP ETag and fills `ServedAt` only when absent.
- Classify every query route as `ProjectionBacked`, `HandlerComputed`, or `Unknown`. Only projection-backed routes may carry authoritative `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, or `LocalOnly` lifecycle evidence; ETags never prove lifecycle or projection version.
- Forward bounded query metadata headers only when their values are present. Cursors and ETags remain opaque and must not be displayed, parsed, or logged as diagnostic detail.
- Generated command controllers may emit `Location` only for a successful `202`, only as an absolute gateway-authoritative command-status URI built from runtime configuration, and must omit it when the target is missing or invalid; external API hosts do not expose a competing status route.
- Sidecar-routed gateway clients must explicitly append `AddEventStoreDaprServiceInvocation(appId, apiToken)` last. Its platform handler removes and replaces any inbound/caller `dapr-app-id` and `dapr-api-token`, remains innermost, and is guarded against per-host reimplementation or omission.
- Projection handlers are asynchronous, cancellation-aware, and identified by `(Domain, ProjectionType)`. `/project/v2` remains the frozen wire envelope, while normalized results use the closed status/checkpoint matrix and advance only after all required durable work and checkpoint save complete.
- Paged projection rebuilds must be replay-equivalent: pages are read optimizations, work remains staged/non-live, cancellation or failure preserves the last complete model, and promotion occurs only after every required projection completes.
- Release and package validation are manifest-governed by `tools/release-packages.json`; source references require explicit `UseHexalithProjectReferences=true`, while unset/false remains package-safe in all configurations and package publication never uses source mode.
- Centralize every source-owned package version in `references/Hexalith.Builds/Props/Directory.Packages.props`; consuming catalogs import it without local version authority, and coupled package families/security patch bands move under grouped compatibility evidence.
- Publish released containers only through .NET SDK container support as one immutable OCI image index with exactly `linux/amd64` and `linux/arm64` child manifests, no nested/extra/unknown/variant platform entries, complete provenance labels, raw-byte digest/size validation, and successful smoke evidence for both immutable child digests.
- Produce and independently validate a canonical `ReleaseIdentity` binding repository, version/tag, source SHA, workflow/build authority, package manifest and hashes, OCI index/child/config chain, and smoke evidence; immutable failed releases remain non-authorizing and are corrected only by a later version.
- High-risk acceptance evidence must inspect persisted state/read-model/CloudEvent data, real topology, security denials, package output, and release registry evidence; HTTP statuses and mock calls alone are smoke signals.
- Gate global-position sharding, folded snapshots, projection cost/sequence guards, event versioning/upcasting, identity validation, and cancellation-contract work behind their named approved specification artifacts before implementation begins.
- Consumer infrastructure removal requires an owner-reviewed, content-bound exact-SHA parity packet, applicable source/package/deployed identity proofs, authenticated role receipts, and a consumer-owner authorization receipt; booleans, free-form approval, tags, or story completion never grant cross-repository mutation authority.
- Keep `v3.94.1` permanently rejected and non-authorizing; it selects no deployed identity and authorizes no deployment, Parties migration, G5 closure, or consumer infrastructure removal.
- Gate the optional payload-protection engine behind `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md`: Story 8.1 authorizes Story 8.2, each later story requires predecessor evidence, and Story 8.11 alone may close G5 after production-backend, golden, dual-provider, release, and rollback proof.
- Implement production operational/application secret retrieval through the canonical DAPR `openbao` component using `secretstores.hashicorp.vault` v1, `secretKeyRef`, DAPR Secrets API access, default-deny per-app scopes, least-privilege policies, TLS verification, readiness gating, bounded in-memory caching, and publish-overlap-acknowledge-revoke rotation.
- Keep OpenBao bootstrap tokens, DAPR API tokens, and TLS trust material as uncommitted platform inputs. Prefer projected token files; allow a Kubernetes Secret only for an explicitly documented bootstrap-only exception, never for downstream application or operational secrets.
- Prove OpenBao integration with a real OpenBao instance through DAPR; LocalDev/in-memory implementations and Azure Container Apps managed DAPR without equivalent component and secret-scope support are not production evidence.
- Implement durable idempotency admission with tenant/digest-key partitioning, domain-separated HMAC-SHA-256 opaque-key digests, collision verification tags, trusted descriptors/fixed retention classes, exact replay, inclusive expiry, metadata-minimized tombstones, fail-closed corrupt/unreadable/unsafe legacy handling, directory-based digest rotation, and recoverable legacy migration.
- Use the production-equivalent OQ8 evidence profile `oq8-postgresql-v1`: DAPR 1.18.x, `statestore` using `state.postgresql` with `actorStateStore: true`, production resiliency, and at least two EventStore hosts with independent sidecars sharing one PostgreSQL backend.
- Preserve compensating-command repair semantics: never edit, delete, or rewrite persisted events to repair business state, and use support-safe structured external errors or domain rejections rather than leaking infrastructure details.
- Use `Hexalith.EventStore.slnx` for restore/build, run tests per project, keep ULID-safe envelope identity handling, forbid `Guid.TryParse` for EventStore identifiers, and follow warnings-as-errors, nullable, code-style, and `ConfigureAwait(false)` rules.
- Keep AOT/trimming, quantitative UI performance budgets, full aggregate/event GDPR erasure, Admin interactive OIDC, aggregate test-kit implementation, and REST generator hardening beyond the approved proof scope out of the current implementation unless their separately tracked gates authorize them.

### UX Design Requirements

UX-DR1: Evolve `src/Hexalith.EventStore.Admin.UI` in place as the single EventStore UI, retaining resource/container identity `eventstore-admin-ui`; do not create a second host or duplicate page implementation.

UX-DR2: Expose exactly one host-level FrontComposer module entry with stable module identity `event-store-admin` and label **Event Store Admin**; keep it selected for all dashboard tabs and deep links.

UX-DR3: Implement one EventStore dashboard whose child navigation uses URL-addressable, keyboard-operable `FluentTabs` for Overview, Commands, Streams & Events, Projections, Tenants & Access, Topology, Storage & Snapshots, Recovery, Deferred & Backlog, and Settings.

UX-DR4: Map every legacy Admin.UI route into its owning dashboard tab or canonical deep link; non-canonical routes redirect without preserving a second page implementation, and `/backups` resolves to Deferred & Backlog or an explicit unsupported state.

UX-DR5: Compose the dashboard with FrontComposer Shell and Contracts.UI plus Blazor Fluent UI V5, resolving all FrontComposer packages through the single Builds-catalog version and using no generated or hand-written per-message MVC controllers.

UX-DR6: Inherit Fluent theme roles for accent, neutral layers, foreground, borders, focus, and status treatments. Do not hard-code captured colors, gradients, custom palettes, legacy Fluent v4/FAST tokens, or redefined theme primitives.

UX-DR7: Meet WCAG 2.2 AA contrast and always pair Success, Warning, Danger, Neutral, stale, denied, failed, and lifecycle colors with readable state text.

UX-DR8: Use Fluent/FrontComposer typography with system font fallbacks, direct work-surface titles, compact section titles, and metadata roles; do not create a CSS heading ramp or use negative letter spacing.

UX-DR9: Use the 4px density system with compact 8px control gaps, 16px repeated-summary gaps, and 24px region gaps through component parameters/tokens; avoid nested cards, decorative floating sections, custom shadows, and marketing-style oversized cards.

UX-DR10: Implement the dashboard shell with a Fluent-themed app bar, compact host navigation, white/neutral content canvas, visible tenant/environment scope, connection freshness, and bounded support-safe utilities.

UX-DR11: Implement the dashboard header with a focusable page/tab title, environment and tenant context, connection status, and safe utility actions; do not use hero copy.

UX-DR12: Implement stat summaries with current values plus explicit evidence state; stale values remain visible only with a stale label and last-successful-refresh time.

UX-DR13: Implement filter bars with Fluent inputs above the grid they affect, persist useful filter state in the URL, and ensure denied filters never disclose tenant or resource existence.

UX-DR14: Implement evidence surfaces with `FluentDataGrid` or FrontComposer grid primitives for commands, streams, events, projections, tenants, topology, storage, recovery, and audit data, supporting sorting/filtering/paging and detail drill-in while keeping rows dense and scannable.

UX-DR15: Implement status badges with `FluentBadge`, accessible text, stable state identifiers/selectors, and no color-only meaning.

UX-DR16: Implement issue banners with `FluentMessageBar` or a FrontComposer equivalent that names the affected scope, operational consequence, and safe next action without raw internals.

UX-DR17: Implement destructive/state-mutating operations through `FluentDialog` with exact target identity, expected effect/evidence, permission context, explicit confirmation and cancellation, accepted-first status, and projection/evidence confirmation before success.

UX-DR18: Implement detail panels with `FluentDrawer`, `FluentDialog`, or FrontComposer panels; when two or more titled sibling sections exist, use one `FluentAccordion` with the primary evidence section expanded, while never hiding a page's only primary grid in an accordion.

UX-DR19: Implement a command lifecycle tracker that distinguishes `Received`, `Processing`, `EventsStored`, `EventsPublished`, `Completed`, `Rejected`, `PublishFailed`, and `TimedOut`, using text plus Fluent status styling.

UX-DR20: Implement a projection freshness indicator that renders `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, `LocalOnly`, or `Unknown`; render the six concrete lifecycle states only for projection-backed provenance, render handler-computed/missing/invalid provenance as `Unknown`, and never count `LocalOnly` as confirmed success.

UX-DR21: Disable mutations by default for every projection state except authoritative `Current`, unless a named consumer-owned exception is documented and tested.

UX-DR22: Implement deferred-operation placeholders as hidden-by-default or disabled/read-only states with the exact message “Unavailable in this release.” and tracking context only; do not render fake forms for backup, restore, import, compaction, GDPR erasure, OIDC login, test-kit, or generator-hardening work.

UX-DR23: If implemented, the command palette must use Fluent dialog/input/list primitives, supplement rather than replace visible navigation, obey tenant/role filtering, and never reveal hidden resources or runnable deferred operations.

UX-DR24: Use skeletons matching the eventual stat/grid layout for cold loading; if the Admin API is unavailable, show a global issue banner and only render last-known data when explicitly marked stale.

UX-DR25: Treat SignalR connection changes as freshness-state changes only; use polling or explicit refresh to retrieve authoritative evidence and keep disconnected/reconnected announcements support-safe.

UX-DR26: Model every mutation as validation → submit → accepted → evidence pending → projection-confirmed or terminal non-success; never collapse HTTP `202`, SignalR, or accepted state into completion.

UX-DR27: Render access denial fail closed with an accessible denied label, route/action context, and safe next action without confirming whether the tenant, user, stream, projection, service, or setting exists; return focus to the initiating control.

UX-DR28: Implement empty states per visible tenant/domain scope without mentioning denied resources; keep protected payloads redacted and show only bounded support metadata.

UX-DR29: Surface dead letters prominently with count, oldest age, affected visible tenant/domain, and role-gated safe retry/archive actions; mutations must be audited and evidence-confirmed.

UX-DR30: Provide inline Fluent validation, prevent submission on invalid or oversized input, avoid echoing raw payloads, and describe EventStore identifier shape without calling it a GUID.

UX-DR31: Preserve the last complete live model during projection rebuilds, show bounded progress when available, and distinguish rebuilding, degraded, unavailable, local-only, stale, and unknown states with their operational consequences.

UX-DR32: Make tabs, grids, dialogs, filters, accordions, command palette, and all actions fully keyboard-operable; provide one focusable page title, a host skip link to dashboard content, accessible names/roles, screen-reader row context, and focus restoration after dialogs and failures.

UX-DR33: Respect reduced motion and use live-region priorities: polite for accepted/evidence-pending/confirmed and freshness transitions, assertive for terminal failure/access denial/rejected destructive actions, and inline association plus polite summary for validation errors.

UX-DR34: Provide stable `data-testid` selectors for dashboard tabs, filters, status badges, dialogs, and evidence rows; tests use stable selectors and state identifiers rather than translated text or incidental Fluent markup.

UX-DR35: Source all visible copy from resource-backed complete strings, preserve labels as translatable while identifiers remain raw, and prohibit runtime sentence assembly, concatenated clauses, and English-only plural grammar.

UX-DR36: At widths `>=1280px`, show full navigation, horizontal tabs, and full grid columns; at `960-1279px`, compact navigation, allow horizontally scrolling tabs, and move secondary metadata to detail panels; below `960px`, collapse host navigation while retaining usable triage/read flows.

UX-DR37: On narrow screens, each mutation must either remain fully usable in a viewport-sized Fluent dialog, be disabled with a reason, or show a support-safe desktop-required state; incident triage, status checks, and simple recovery visibility must remain available.

UX-DR38: Never render bearer tokens, decoded JWTs, raw EventStore metadata or payloads, protected payloads, stack traces, cursors, ETags, secret values, or unbounded SignalR metadata; expose safe identifiers only when contractually required and keep every admin mutation attributable.

UX-DR39: Implement the incident-recovery journey so an operator can identify stale health, inspect protected dead-letter evidence, confirm a retry, see accepted/evidence-pending state, and verify reduced dead-letter count plus safe audit evidence without raw payload or stack-trace disclosure.

UX-DR40: Implement tenant-access mutation journeys so visible-scope filtering, current-freshness gating, exact tenant/user/role confirmation, accepted/evidence-pending status, projection-confirmed role updates, support-safe audit evidence, and fail-closed denied states are testable.

UX-DR41: Implement command-investigation journeys that search safe message/correlation identifiers, distinguish stored from published events, link to protected stream evidence, expose stale projection state, and route committed-but-unpublished cases to recovery without implying the command should be resubmitted.

UX-DR42: Keep the Sample UI as an accepted-submission demonstration and the Tenants UI as a projection-confirmed workflow: both use EventStore clients, show evidence-pending after submit, time out to pending/stale rather than success, and confirm only after authoritative read-model metadata changes.

### FR Coverage Map

FR1: Epic 1 - Domain modules remain domain-centric while EventStore supplies reusable platform infrastructure.
FR2: Epic 1 - Domain authors receive the canonical domain-service SDK host shape.
FR3: Epic 1 - Domain services expose the canonical DAPR-facing endpoints.
FR4: Epic 1 owns handler discovery, gateway routing, response metadata, provenance and lifecycle. Epic 2 owns consumer use of authoritative provenance.
FR5: Epic 1 - Read models use generic lifecycle, erasure, ETag-aware write, and coordinated batch contracts.
FR6: Epic 1 - Query paging uses a reusable protected cursor codec.
FR7: Epic 1 - Domains receive asynchronous multi-projection and domain-event consumer seams.
FR8: Epic 1 - Domain modules receive reusable Aspire, telemetry, and health extensions.
FR9: Epic 1 - Sample and Tenants adopt the shared SDK and remove duplicated infrastructure.
FR10: Epic 1 - DomainService and ServiceDefaults join the manifest-governed package set.
FR11: Epic 2 - Developers receive the REST source-generator contract seam.
FR12: Epic 2 - Generated controllers provide typed gateway delegation, metadata, safe errors, and authoritative status locations.
FR13: Epic 2 - Generated APIs live in dedicated external hosts while UI hosts remain client consumers.
FR14: Epic 2 - Sample proves the contracts-only library and generated external API host pattern.
FR15: Epic 2 - Tenants proves external generated APIs and metadata-aware UI client consumption.
FR16: Epic 2 - Projection notifications gain scoped, bounded detail while preserving signal-only compatibility.
FR17: Epic 3 - Live-sidecar tests move to a dedicated integration workflow with readiness handling.
FR18: Epic 3 - Maintainers can override the DAPR actor timeout without changing its production default.
FR19: Epic 3 - Root-declared submodules and repository paths use the `references/` layout.
FR20: Epic 3 - Aspire exposes Keycloak under the stable `security` resource identity.
FR21: Epic 3 - Dependency selection and central version authority remain package-safe and reproducible.
FR22: Epic 3 - Build, test, pack, and release commands assert package mode and exclude submodule projects.
FR23: Epic 4 - Event positions, CloudEvent identity, and duplicate command results remain stable.
FR24: Epic 4 - Global-position sharding proceeds only through an updated approved ordering specification.
FR25: Epic 3 - CI uses shared security gates, pinned actions, and manifest-defined package scope.
FR26: Epic 5 - Immediate security, tenant-filter, secret, admin, CLI, and identity defects fail closed.
FR27: Epic 4 - Durable tenant/key admission prevents conflicting, expired, corrupt, or replayed work from causing duplicate effects.
FR28: Epic 5 - Internal and administrative trust boundaries require application credentials and reject wire-asserted privilege.
FR29: Epic 4 - Replay dispatch is deterministic and all payload paths share canonical serialization.
FR30: Epic 4 - Committed-but-unpublished events recover without command resubmission.
FR31: Epic 4 - Append fencing decisions follow live two-writer and DAPR conflict evidence.
FR32: Epic 5 - AppHost runtime topology, DAPR ACLs, components, key prefixes, tests, and deployment posture remain aligned.
FR33: Epic 6 - Long-lived streams gain bounded snapshot/projection cost, sequence guards, schema evolution, identity validation, and cancellation seams.
FR34: Epic 7 - Operators gain explicit delivery semantics, recovery, audited administration, honest UI states, OpenBao secrets, health, and integration evidence.
FR35: Epic 7 - Deferred GDPR erasure, Admin OIDC, aggregate test kit, and generator-hardening capabilities remain explicitly tracked.
FR36: Epics 1 and 3 - Epic 1 closes source/package projection-query parity; Epic 3 closes exact-lineage deployed-runtime parity without treating rejected `v3.94.1` as authorization. Stories 3.19 and 3.20 own the FR36-C3 to FR36-C5 release, promotion, and consumer-removal authority slices.
FR37: Epic 8 - Domains can opt into the shared payload-protection engine only after specification, implementation, production-backend, compatibility, release, rollback, and G5 evidence.

### Stable Clause Ledger

One primary story is accountable for each outcome in [PRD §7.1](prd.md#71-stable-clause-acceptance-and-closure). Listed supporting stories retain responsibility for their own deliverables. Story 9.4 must review these assignments and bind exact passing evidence for each complete clause. `pending` means that the clause-level evidence identity has yet to be recorded here. Individual story records retain their existing technical results.

| Clause | Primary story | Named supporting stories | Evidence identity |
| --- | --- | --- | --- |
| FR4-C1 | 1.2 | 2.19 | pending |
| FR4-C2 | 1.2 | 1.16, 2.7 | pending |
| FR4-C3 | 1.2 | 2.7, 2.11, 2.18 | pending |
| FR4-C4 | 1.2 | 2.11 | pending |
| FR4-C5 | 1.16 | 2.7, 2.11 | pending |
| FR4-C6 | 2.11 | 1.2, 1.16 | pending |
| FR5-C1 | 1.3 | — | pending |
| FR5-C2 | 1.14 | — | pending |
| FR5-C3 | 1.15 | — | pending |
| FR7-C1 | 1.17 | — | pending |
| FR7-C2 | 1.6 | — | pending |
| FR7-C3 | 1.15 | — | pending |
| FR7-C4 | 1.18 | — | pending |
| FR7-C5 | 1.19 | — | pending |
| FR12-C1 | 2.2 | — | pending |
| FR12-C2 | 2.14 | — | pending |
| FR12-C3 | 2.15 | 2.9 | pending |
| FR12-C4 | 2.15 | 2.9 | pending |
| FR26-C1 | 5.1 | — | pending |
| FR26-C2 | 5.2 | 5.15 | pending |
| FR26-C3 | 5.3 | — | pending |
| FR26-C4 | 5.4 | — | pending |
| FR33-C1 | 6.1 | — | pending |
| FR33-C2 | 6.2 | — | pending |
| FR33-C3 | 6.3 | — | pending |
| FR33-C4 | 6.4 | — | pending |
| FR33-C5 | 6.5 | 6.5a, 6.5b, 6.5c, 6.5d | pending |
| FR33-C6 | 6.6 | — | pending |
| FR34-C1 | 7.1 | 7.23 | pending |
| FR34-C2 | 7.2 | — | pending |
| FR34-C3 | 7.3 | — | pending |
| FR34-C4 | 7.4 | — | pending |
| FR34-C5 | 7.5 | — | pending |
| FR34-C6 | 7.6 | — | pending |
| FR34-C7 | 7.7 | — | pending |
| FR34-C8 | 7.8 | — | pending |
| FR34-C9 | 7.9 | — | pending |
| FR34-C10 | 7.10 | 7.11 | pending |
| FR34-C11 | 7.20 | 7.14, 7.19 | pending |
| FR36-C1 | 1.20 | — | pending |
| FR36-C2 | 3.15 | — | pending |
| FR36-C3 | 3.19 | — | pending |
| FR36-C4 | 3.20 | — | pending |
| FR36-C5 | 3.20 | — | pending |
| NFR17-C1 | 7.6 | — | pending |
| NFR17-C2 | 7.7 | — | pending |
| NFR17-C3 | 7.8 | — | pending |
| NFR17-C4 | 7.9 | — | pending |
| NFR17-C5 | 7.21 | — | pending |

## Epic List

### Epic 1: Domain Authors Can Ship Domain-Centric Services
Domain authors can build complete EventStore-backed services without recreating hosting, query, projection, persistence, cursor, telemetry, health, or Aspire infrastructure; existing consuming modules may remove equivalent local projection/query infrastructure only after owner-approved source/package parity.
**Primary users:** Domain authors, EventStore platform maintainers, and consuming-module owners
**FRs covered:** FR1-FR10, FR36 source/package parity
**Cross-cutting coverage:** NFR6, NFR8, NFR12, NFR16
**Implementation notes:** Deliver a complete canonical host and SDK adoption path before downstream integration work. FR36 closure requires persisted production-path evidence, an exact approved EventStore SHA, and owner review; it is not implied by API presence.

### Epic 2: API and UI Developers Get Safe Integration Surfaces
Developers can expose typed external REST APIs and build interactive clients through supported gateway contracts while preserving metadata, scoping, and projection truth.
**Primary users:** External API host developers, interactive UI developers, and domain integrators
**FRs covered:** FR11-FR16
**Story set.** 2.1–2.20. Story 2.13 closed on 2026-10-25 under the accepted SignalR Redis exception. It supports FR16, NFR5, NFR12, NFR15, NFR16 and PRD §8.4. Story 2.8 owns the notification contract. Story 2.14 owns G-TENANT for FR12-C2 and FR15's platform-operation and tenant-boundary slice. Story 2.15 (`done` 2026-11-29) owns G-STATUS-ID for FR12-C3 and FR12-C4 (generated-REST slice), and Story 2.20 (`backlog`, added 2026-11-29) owns retiring the gateway GET correlation fallback under OR21/NFR12. Stories 2.16 and 2.17 own NFR5 and NFR13 respectively. Stories 2.18 (conditional query validators) and 2.19 (query failure classification and redaction) remain tracked in the sprint tracker. [October assignments](sprint-change-proposal-2026-10-07.md) · [2026-11-29 readiness decisions](sprint-change-proposal-2026-11-29-readiness-decisions.md) · [Sprint tracker](../implementation-artifacts/sprint-status.yaml)
**Cross-cutting coverage:** NFR2, NFR5, NFR12-NFR16; UX-DR42, with shared consumer-flow acceptance coverage for UX-DR20, UX-DR25-UX-DR27, UX-DR30, UX-DR38, and UX-DR40
**Implementation notes:** Build on the completed gateway and metadata seams from Epic 1, but deliver dedicated external API hosts and client-only interactive hosts as a complete, independently usable integration pattern. Preserve route-bound query provenance, gateway-authoritative absolute-or-absent command-status locations, and handler-owned replacement of outbound DAPR control-plane headers.

### Epic 3: Maintainers Can Release Reproducible, Verifiable Artifacts
Maintainers can build, test, package, publish, and verify EventStore independently of local checkout state, reject invalid candidates without granting authority, and prove exact package and deployed-runtime lineage for a conforming release.
**Primary users:** Release maintainers, platform maintainers, deployment operators, and consuming-module owners
**FRs covered:** FR17-FR22, FR25, FR36 deployed-runtime parity (FR36-C2) and the FR36-C3 to FR36-C5 publication and consumer-removal authority slices
**Story set:** 3.1–3.24; backlog 3.17 supports FR5/FR8/FR32/FR34, NFR12/NFR17 and PRD §8.4 through evaluated boundary inventory/enforcement. Backlog 3.18 owns G-COMPAT and NFR12's public-surface inventory slice; 3.19 (in progress) owns FR36-C3 and G-PUBLICATION-AUTH; 3.20 owns FR36-C4, FR36-C5, and G-CONSUMER (`sprint-change-proposal-2026-10-07.md`). Story 3.21 (in progress; [qualification spec](../implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md)) qualifies the DAPR runtime pin and durable-broker candidates for the AD-26 profile (`sprint-change-proposal-2026-10-07-architecture-routing.md`). Backlog 3.24 (added 2026-11-29, [readiness decisions](sprint-change-proposal-2026-11-29-readiness-decisions.md)) owns OR30 MediatR removal across EventStore Host, Gateway, and Server.
**Evidence-storage correction (2026-10-21):** Backlog 3.22 bounds qualification output and Git admission; 3.23 retires selected bulky evidence after consumer migration and verified durable retrieval. Hexalith.AI.Tools owns the shared `/pushall` prerequisite; these stories do not reopen completed runtime stories.
**Evidence-storage simplification (2026-10-23):** The owner replaced that plan with one rule — proof is the repository's tests plus CI, recorded in the story or spec — and the [evidence-storage simplification spec](../implementation-artifacts/spec-evidence-storage-simplification.md) removed all committed evidence and its machinery. Stories 3.22 and 3.23 are closed `done` as superseded; no external store, manifest or materialization lane is built.
**Cross-cutting coverage:** NFR9-NFR11, NFR16-NFR17; supporting NFR12 for 3.17 boundary compatibility
**Implementation notes:** Repository and release reliability delivers value independently of later runtime work. `v3.94.1` remains immutable rejected evidence; only the separately authorized corrective release plus independent Story 3.15 verification may establish positive deployed-runtime parity. Planning, implementation, approval of this epic, and story completion never authorize an external publication; each external release mutation requires its separately bound durable authority record.

### Epic 4: Operators Can Trust Command and Event Integrity
Operators can rely on stable event identity, durable idempotency admission, deterministic replay, crash recovery, and evidence-driven append behavior under concurrency and failure.
**Primary users:** Platform operators, domain authors, and reliability engineers
**FRs covered:** FR23, FR24, FR27, FR29-FR31
**Story set:** 4.1–4.17; Story 4.6 (`done` 2026-11-29 for planning-only specification renegotiation; v1 stays runtime authority and v2 implementation is post-MVP per PRD §9.2); backlog 4.16 owns G-APPEND under the 2026-11-29 Path C1 decision (PostgreSQL storage-level trigger + `StateRevision` + 5.6/5.7 DB role isolation under AD-34 exception, pending `bmad-architecture` amendment; [readiness decisions](sprint-change-proposal-2026-11-29-readiness-decisions.md)) and 4.17 owns G-OQ8 governing-design authority (`sprint-change-proposal-2026-10-07.md`).
**Cross-cutting coverage:** NFR6-NFR7, NFR16
**Implementation notes:** Apply the approved OQ8 authority and its strict internal sequence. Global-position sharding and append fencing remain specification/evidence-first; no later story may retroactively make an earlier unsafe outcome executable.

### Epic 5: Tenants and Administrators Are Protected by Fail-Closed Boundaries
Tenants and administrators receive consistent fail-closed authentication, authorization, tenant isolation, internal endpoint protection, and runtime topology enforcement.
**Primary users:** Tenant administrators, security engineers, and platform operators
**FRs covered:** FR26, FR28, FR32
**Story set.** 5.1–5.15. Story 5.11 owns G-AUTH-HOSTS and NFR3's all-host conformance. For the AD-33 route and idempotency catalog, Story 5.12 owns declarations, schema, codec and declared-target parity for Stories 2.14 and 2.15, subject to their remaining gates. Story 5.13 owns runtime enforcement, exhaustive runtime parity and activation. Story 5.14 owns the NFR1 authenticated fallback and protection of Dapr framework routes under AD-16. On 2026-11-20 the tracker records 5.11 and 5.15 (isolating tenant and global Admin storage indexes) as `backlog`. [October routing](sprint-change-proposal-2026-10-07-architecture-routing.md) · [Sprint tracker](../implementation-artifacts/sprint-status.yaml)
**Cross-cutting coverage:** NFR1-NFR4, NFR16-NFR17
**Implementation notes:** Land Phase 0 safe fixes before any dependent surface regardless of epic numbering. Treat application authorization, AppHost topology, DAPR YAML, scopes, ACLs, and denial evidence as one aligned security posture.

### Epic 6: Long-Lived Streams Remain Efficient and Evolvable
Platform users can operate growing event streams with bounded snapshot/projection cost, sequence-safe updates, schema evolution, identity validation, and cancellation-aware APIs.
**Primary users:** Domain authors, EventStore maintainers, and operators of long-lived streams
**FRs covered:** FR33
**Story set:** 6.1–6.7, including 6.5a–6.5d; Story 6.3 owns G-NFR8, and 6.7 owns NFR18 and G-NFR18 (`sprint-change-proposal-2026-10-07.md`).
**Cross-cutting coverage:** NFR8, NFR12, NFR18
**Implementation notes:** Keep folded snapshots, projection cost/sequence behavior, and event versioning/upcasting behind their named approved specifications. Each implementation slice must preserve prior correctness and compatibility guarantees.

### Epic 7: Operators Can Diagnose, Recover, and Administer Honestly
Operators can inspect delivery and projection evidence, recover poison events, use an accessible consolidated Admin UI, retrieve production secrets safely, and distinguish implemented, unavailable, accepted, and confirmed operations.
**Primary users:** Administrators, platform operators, support engineers, and incident responders
**FRs covered:** FR34, FR35
**Story set.** 7.1–7.23. Story 7.21 owns NFR17-C5 crypto-shred boundaries, 7.22 owns the AD-26 restore-posture input, and 7.23 owns stream identity and committed activity counts. The 2026-11-20 tracker records all three as `backlog`. [October routing](sprint-change-proposal-2026-10-07-architecture-routing.md) · [Sprint tracker](../implementation-artifacts/sprint-status.yaml)
**Cross-cutting coverage:** NFR1-NFR2, NFR4-NFR6, NFR14-NFR17; primary implementation ownership for UX-DR1-UX-DR41
**Implementation notes:** Retain one cohesive operator outcome, but decompose it into small journey-focused stories for delivery, recovery, Admin UI, OpenBao, deployment, integration evidence, and backlog visibility. Each story owns one operator journey or one bounded infrastructure/evidence contract that fits a single development-agent context. Never recreate an oversized multi-concern story or render deferred work as functional.

### Epic 8: Domains Can Opt Into Portable Payload Protection - Post-MVP
Domain modules can opt into an EventStore-owned, provider-neutral payload-protection engine with stable formats, production backend proof, compatibility, release provenance, and rollback evidence.
**Primary users:** Domain owners, security architects, EventStore maintainers, and provider/operators
**FRs covered:** FR37
**Cross-cutting coverage:** NFR1-NFR4, NFR7, NFR9-NFR12, NFR16-NFR17, NFR19
**Implementation notes:** This post-MVP epic is strictly sequential: the approved security specification authorizes implementation, predecessor evidence gates every later slice, and Story 8.11 alone may close G5 after production-backend, golden, dual-provider, release, and rollback proof.

### Epic 9: Phase 4 Gate Decisions Are Machine-Enforced And Approved At A Declared Assurance Level *(Retired by supersession 2026-11-29)*
*Historical intent:* Gate evaluators can prove which failed gate a corrective change is authorized to fix, and that every high-risk gate result was validated in sealed CI and approved at the Assurance Control level the owner-role registry requires, with that level labelled on every result.
**Primary users:** Product owner, Test Architect, gate evaluators, release and deployment owners
**FRs covered:** none (governance). **Refinements owned:** OR7, OR8, OR10, OR13, OR27, OR28; gates G-HIGH-RISK, G-CLAUSE, G-MVP-COVERAGE, and G-BASELINE (all retired by supersession 2026-11-29)
**Story set:** 9.1–9.5 (all closed `done` by supersession: 9.1 on 2026-10-23; 9.2–9.5 on 2026-11-29)
**Cross-cutting coverage:** supporting NFR7, NFR12, NFR16 as listed by G-HIGH-RISK; closes none of them
**Implementation notes:** Added by `sprint-change-proposal-2026-09-26.md` and extended by `sprint-change-proposal-2026-10-07.md`. **Retired by supersession (2026-11-29):** Per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md), custom Phase 4 seal workflows, per-story completion adapters, `phase-4-gate-risk-matrix.json`, `owner-role-registry.json`, JSON issue-comment approvals, the 24-hour cooldown, and custom Python baseline/clause/MVP-coverage validators (Stories 9.2–9.5) are retired in favor of standard GitHub PR + required green CI checks + explicit maintainer PR approval/merge. Epic 9 is closed `done` (retired by supersession).

**Sequencing rule:** Epic numbers organize product outcomes; they do not grant blanket execution authority. Architecture decisions, safety prerequisites, exact evidence gates, and backward-only story dependencies govern implementation order. Relevant Epic 5 Phase 0 protections must precede exposed or administrative surfaces even when those surfaces have lower epic numbers.

**Historical continuity rule:** Before creating stories, compare the Git `HEAD` version of the former `epics.md` and the dated story-ID migrations as historical identity and omission-detection references, never as bulk-restoration sources. Account for all 107 historical stories as retained, corrected, superseded, or intentionally replaced; no story silently disappears. Preserve valid story IDs, supersession records, named evidence gates, and the explicit 3.13-3.15, 4.9-4.15, 7.14/7.19/7.20, and 8.1-8.11 sequences, but never carry forward a completion, approval, or authorization claim contradicted by current authority. The five confirmed input documents remain requirements authority; every conflict is recorded and surfaced for review rather than silently resolved from historical text.

**FR36 completion rule:** FR36 is partitioned into five stable clauses with four primary owners: source/package parity FR36-C1 (Story 1.20), deployed-runtime parity FR36-C2 (Story 3.15), release-availability and production-promotion authority FR36-C3 (Story 3.19), and the consumer-removal manifest and per-consumer receipts FR36-C4 and FR36-C5 (Story 3.20). FR36 is complete only when all five clauses close under their distinct evidence and approval gates. No single slice, and no rejected release candidate, closes the whole requirement (amended by `sprint-change-proposal-2026-10-07.md`).

**MVP boundary rule:** No Phase 4 MVP epic, story, readiness gate, or completion claim may depend on Epic 8. Epic 8 remains a separately gated post-MVP commitment.

**Operator value-chain rule:** Epic 4 produces trustworthy command/event evidence, Epic 5 protects that evidence and its access paths, and Epic 7 presents and acts on it. Each epic must deliver its own complete outcome without weakening or claiming completion for the others.

**Story traceability rule:** Every story must name its FR, NFR, UX-DR, and architecture-constraint coverage, plus the focused validation evidence required for acceptance. Step 3 must establish complete story-level coverage before the epic plan can claim completion; epic-level coverage never substitutes for story-level ownership or proof.

**External-authority rule:** When release, security, platform, test, consumer-owner, or provider/operator approval is unavailable, the story records the exact approval as an explicit gate or blocker. Planning never assumes that future approval will be granted and never substitutes self-declared roles, booleans, or story completion for authenticated authority.

**Primary-ownership rule:** Every FR, NFR, and UX-DR has exactly one primary story owner. Where a requirement is genuinely multi-part it may be partitioned into explicitly named, disjoint slices, each with exactly one primary owner and a stated completion rule saying that no slice closes the whole requirement; an unqualified primary claim on a requirement another story also claims unqualified is forbidden. Supporting stories identify themselves as supporting coverage and cannot independently close the requirement; duplicated cross-cutting evidence never creates ambiguous completion authority.

**FR12 completion rule:** FR12 is partitioned into four stable clauses with three primary owners: discovery, controller emission, gateway delegation, query-metadata headers, diagnostics, `304`, and safe Problem Details (FR12-C1, Story 2.2); compiled tenant canonicalization with every NFR2 rejection before downstream work (FR12-C2, Story 2.14); and `MessageId`-only status `Location` selection that a `CorrelationId` can never drive (FR12-C3 and FR12-C4, Story 2.15). Story 2.9 is retained as supporting history for the absolute-or-absent `Location` delivery; its `MessageId ?? CorrelationId` fallback is superseded by Story 2.15. FR12 is complete only when every clause closes under its own evidence. No slice closes the whole requirement, and no story outside these owners may claim primary FR12 ownership (amended by `sprint-change-proposal-2026-10-07.md`).

**FR15 completion rule:** FR15 is partitioned into six disjoint slices with distinct primary owners: Tenants contract metadata and routes (Story 2.4), the dedicated external Tenants API host (Story 2.5), Tenants UI client-library alignment and UX evidence (Story 2.6), Tenants query-provenance consumption (Story 2.11), Tenants runtime identity and package-mode validation (Story 2.12), and the platform-operation and tenant-boundary slice, which applies the AD-27 canonical tenant contract (Story 2.14, `sprint-change-proposal-2026-10-07.md`). FR15 is complete only when all six slices close under their own evidence. No single slice closes the whole requirement.

**Dependency rule:** Every story declares explicit backward-only prerequisites, including cross-epic safety prerequisites where required. Epic numbers are organizational labels and must not be interpreted as the dependency graph.

**Boundary-proof rule:** Epics 1, 2, 4, and 5 must deliver early producer/consumer contract evidence for query metadata, provenance, command status, event/recovery evidence, and fail-closed denial semantics before Epic 7 integrates or presents those contracts.

**Evidence-state rule:** `evidence-ready` is distinct from `externally-authorized` and `mutation-complete`. Preparing or validating evidence never authorizes publication, deployment, consumer infrastructure removal, or another external mutation; only the exact required authority plus successful bound mutation reaches the latter state.

**Post-MVP additive rule:** Epic 8 remains additive, opt-in, and disabled by default. Phase 4 MVP code must not require payload-protection engine packages, provider credentials, or engine runtime services, and the existing no-op/default behavior remains valid until explicit registration.

**Dapr policy application (2026-10-05):** This bounded planning slice adds 2.13/3.17 and conditional 8.6 qualification, preserving all existing primary requirement identities, historical approvals, tracker values, readiness/production blocks, shared authority/fixtures/validators and 8.3 frozen intent. The draft crypto amendment is unapproved. Input/evidence digests remain unchanged; this slice does not close OR8/OR14 or establish a renewed approved baseline.

**Source-drift rule (retired by supersession 2026-11-29):** The frontmatter `inputDocumentDigests` map is retained as a historical snapshot only. Per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md), custom Story 9.3 / `G-BASELINE` digest-recomputation drift checks are retired; planning changes are reconciled via standard BMAD planning reviews, GitHub PRs, and explicit maintainer approval.

## Epic 1: Domain Authors Can Ship Domain-Centric Services

Domain authors can build complete EventStore-backed services without recreating hosting, query, projection, persistence, cursor, telemetry, health, or Aspire infrastructure; existing consuming modules may remove equivalent local projection/query infrastructure only after owner-approved source/package parity.

### Story 1.1: Canonical Domain-Service SDK Host

As a domain author,
I want a canonical EventStore domain-service SDK host,
So that I can run a domain module with platform-provided hosting and DAPR endpoints instead of hand-written boilerplate.

**Requirements coverage:** Primary FR2 and FR3; supporting FR1; no primary NFR or UX-DR ownership.

**Architecture constraints:** AD-1 and AD-2; brownfield evolution only.

**Dependencies:** None. This story establishes the first Epic 1 platform seam and has no future-story dependency.

**Historical reconciliation:** Retained as Story 1.1. The July migration and `spec-1-1-canonical-domain-service-sdk-host.md` record it as done. The regenerated scope preserves its contract-hardening evidence without treating full Sample adoption - which remains Story 1.8 - as a dependency.

**Acceptance Criteria:**

**Given** a domain-service host calls `AddEventStoreDomainService()` and `UseEventStoreDomainService()`
**When** the host is built
**Then** service defaults, EventStore activation, and domain assembly discovery are registered
**And** the host requires no hand-written request router, default endpoint, or operational-metadata wiring.

**Given** the canonical host is mapped
**When** its route table is inspected
**Then** `/`, `/health`, `/alive`, `/ready`, `/process`, `/replay-state`, `/query`, `/project`, and `/admin/operational-index-metadata` are present with their contractually correct HTTP methods
**And** `MapEventStoreDomainService()` remains available for advanced/manual mapping.

**Given** an application maps an exact POST-capable `/project` route before SDK mapping
**When** `MapEventStoreDomainService()` or `UseEventStoreDomainService()` runs
**Then** the SDK preserves the application route and does not create an ambiguous duplicate
**And** a GET-only `/project` route does not suppress the SDK-owned POST projection endpoint.

**Given** the Sample host is inspected as the canonical proof fixture
**When** domain-module guardrails run
**Then** it uses the DomainService SDK and Sample contracts without a direct DAPR package reference
**And** normal mode contains no hand-written router, default-endpoint, or operational-metadata plumbing while the intentional fault-injection route remains allowed.

**Given** getting-started guidance is inspected
**When** it describes the first domain-service host
**Then** it uses `AddEventStoreDomainService()` and `UseEventStoreDomainService()`
**And** it does not instruct domain authors to recreate platform infrastructure.

**Given** Story 1.1 validation runs
**When** `dotnet test tests/Hexalith.EventStore.DomainService.Tests/`, `dotnet test tests/Hexalith.EventStore.Sample.Tests/`, and `dotnet build Hexalith.EventStore.slnx --configuration Release` execute
**Then** focused host, route, guardrail, and Sample tests pass
**And** the Release build completes with zero warnings and errors.

### Story 1.2: Domain Query Routing and Response Provenance

As a domain author,
I want domain query handlers discovered and invoked with trustworthy response provenance,
So that consumers receive results through the correct route without mistaking handler-computed data for projection-backed evidence.

**Requirements coverage:** Primary FR4-C1 through FR4-C4 for discovery, routing, metadata propagation and authoritative response classification. Supports FR4-C6, FR36, NFR8 and NFR16; supports UX-DR20, UX-DR21, UX-DR25, UX-DR26, and UX-DR31 at the platform-contract boundary.

**Architecture constraints:** AD-2, AD-3, AD-12, AD-14, and AD-15.

**Dependencies:** Story 1.1 only.

**Historical reconciliation:** Retained as Story 1.2 and recorded as done. This scope consolidates the former Story 1.2 routing contract and former Story 2.8 provenance contract. Generated REST and Tenants consumption remains Story 2.11; Tenants producer cleanup remains Story 4.7.

**Acceptance Criteria:**

**Given** a domain service contains one or more `IDomainQueryHandler` implementations
**When** its SDK host starts
**Then** handlers are discovered and registered by domain and query type
**And** duplicate routes fail deterministically rather than selecting the first match.

**Given** handler routes have been discovered
**When** operational index metadata is advertised and materialized by the gateway
**Then** every supported query type is included without losing command, event, aggregate, or projection metadata
**And** unavailable or invalid handler metadata causes safe fallback rather than unsafe handler routing.

**Given** a submitted query matches an advertised handler route
**When** `HandlerAwareQueryRouter` selects the execution path
**Then** it invokes the domain handler through `/query` and stamps the response `HandlerComputed`
**And** unsupported queries continue through the projection-actor route and are stamped `ProjectionBacked`.

**Given** query metadata crosses the platform
**When** it passes through `QueryResult`, `QueryRouterResult`, `SubmitQueryResult`, `SubmitQueryResponse`, and `EventStoreQueryResult`
**Then** provenance, freshness, projection version, paging, degraded state, warnings, ETag, served-at, and not-modified evidence are propagated additively
**And** existing public constructors, factories, deconstruction, DataContract payloads, and legacy payloads remain compatible.

**Given** the selected route is `HandlerComputed` or `Unknown`
**When** the gateway normalizes the response
**Then** it exposes no projection ETag, projection version, stale state, or projection-confirmed freshness
**And** it preserves unrelated authoritative evidence such as served-at, paging, degraded state, and warning codes.

**Given** the selected route is `ProjectionBacked`
**When** genuine persisted read-model evidence is returned
**Then** projection version and freshness traverse the complete production query path unchanged
**And** the HTTP ETag remains an opaque representation validator rather than being interpreted as projection version or lifecycle evidence.

**Given** a conditional request or explicit freshness policy
**When** route provenance is not authoritatively `ProjectionBacked`
**Then** the gateway does not return a projection-derived `304` or validator
**And** `RequireFresh` or `MaxStaleness` fails closed using `query_projection_stale` unless the required authoritative evidence is available.

**Given** raw and typed .NET gateway clients receive query responses
**When** provenance is present, missing, invalid, duplicated, or contradictory
**Then** canonical provenance is preserved when trustworthy and otherwise normalized to `Unknown`
**And** projection-looking evidence is removed whenever provenance cannot support it.

**Given** Story 1.2 validation runs
**When** the Release build, focused contract, client, domain-service, query-routing, server tests, and persisted-path gateway proof execute
**Then** routing, fallback, compatibility, provenance, freshness, and conditional-request behavior pass under warnings-as-errors
**And** the real-path proof covers handler execution, persisted projection evidence, strong ETag/`304`, and legacy provenance defaulting to `Unknown`.

### Story 1.3: Persisted Read-Model Store and Write Policy

As a domain projection author,
I want a platform-owned persisted read-model store and write policy,
So that ETag-aware reads, writes, and bounded merge retries behave consistently without domain-owned DAPR state wrappers.

**Requirements coverage:** Primary FR5-C1 (ETag-aware persisted reads and writes). Supports FR36; supporting NFR7 and NFR16.

**Architecture constraints:** AD-2, AD-12, and AD-14; additive public contracts and optimistic concurrency.

**Dependencies:** Story 1.1. Story 1.2 metadata behavior must remain compatible but is not an implementation prerequisite.

**Historical reconciliation:** Retained as Story 1.3 and recorded as done. The former oversized generic-read-model-and-cursor scope is divided across Stories 1.3, 1.4, and 1.5 without reopening completed behavior.

**Acceptance Criteria:**

**Given** a projection or query handler uses `IReadModelStore`
**When** it reads, creates, or replaces a read-model entry
**Then** the DAPR adapter preserves keys, values, ETags, cancellation, and first-write concurrency
**And** concurrency conflicts return a deterministic unsuccessful result while infrastructure failures propagate.

**Given** a domain author uses `ReadModelWritePolicy`
**When** an aggregate entry or singleton/index entry is updated, applied, or merged
**Then** aggregate writes observe ETag concurrency and index merges use a bounded retry budget
**And** persistent conflict exhaustion is reported deterministically rather than retried without limit.

**Given** the public registration seam is used
**When** services resolve the production store and write policy
**Then** the contracts remain additive, independently configurable, and cancellation-aware
**And** no consumer-domain or Tenants source change is required.

**Given** Story 1.3 validation runs
**When** success, first write, conflict, retry, retry exhaustion, cancellation, and DAPR failure are exercised
**Then** focused client tests verify observable results and stored state rather than mock call counts alone
**And** `dotnet test tests/Hexalith.EventStore.Client.Tests/ --configuration Release` and `dotnet build Hexalith.EventStore.slnx --configuration Release` pass under warnings-as-errors.

### Story 1.4: Deterministic Read-Model Testing Fake

As a domain test author,
I want an in-memory read-model fake with production-equivalent observable semantics,
So that conflict, retry, partial-failure, and JSON round-trip behavior can be tested without live DAPR infrastructure.

**Requirements coverage:** Supports primary FR5 and FR36; supporting NFR16.

**Architecture constraints:** AD-12; test doubles must reproduce the public storage contract without being represented as live integration evidence.

**Dependencies:** Story 1.3.

**Historical reconciliation:** Retained as Story 1.4 and recorded as done. This is the deterministic-testing portion separated from the former Story 1.3 composite scope.

**Acceptance Criteria:**

**Given** a test uses the platform in-memory read-model store
**When** entries are saved, read, replaced, or deleted
**Then** first-write and ETag behavior match the production store contract
**And** values cross a JSON serialization boundary rather than sharing mutable object references.

**Given** a test configures a conflict or partial failure
**When** the named read-model operation and attempt execute
**Then** the failure occurs deterministically at that boundary and retry behavior is reproducible
**And** unrelated keys, operations, and attempts remain unaffected.

**Given** fake and production contract scenarios are compared
**When** success, concurrency conflict, retry exhaustion, cancellation, and deletion are exercised
**Then** their public outcomes agree wherever the shared contract applies
**And** fake-only proof is explicitly distinguished from persisted-path or live DAPR evidence.

**Given** Story 1.4 validation runs
**When** `dotnet test tests/Hexalith.EventStore.Testing.Tests/ --configuration Release` and the focused in-memory store tests in `tests/Hexalith.EventStore.Client.Tests/` execute
**Then** deterministic storage, cloning, ETag, and fault-injection tests pass under warnings-as-errors.

### Story 1.5: Protected Query Cursor Codec

As a domain query author,
I want a reusable protected query cursor codec,
So that paged queries preserve opaque scope without exposing or trusting client-controlled cursor internals.

**Requirements coverage:** Primary FR6; supporting NFR2 and NFR16.

**Architecture constraints:** AD-10, AD-12, and AD-14; opaque, bounded, purpose-isolated cursor contracts.

**Dependencies:** Story 1.2 for metadata carriage and Story 1.3 for the related domain-author registration surface.

**Historical reconciliation:** Retained as Story 1.5 and recorded as done. This is the cursor and paging-contract portion separated from the former Story 1.3 composite scope.

**Acceptance Criteria:**

**Given** a handler encodes a cursor using `IQueryCursorCodec` and `QueryCursorScope`
**When** the cursor is decoded using the same caller-supplied Data Protection purpose and scope
**Then** the bounded payload round-trips without revealing its protected internals
**And** registration remains opt-in because the platform cannot safely invent a cross-domain protection purpose.

**Given** cursor input has the wrong tenant, domain, query type, purpose, or key ring
**When** it is decoded
**Then** wrong scope, malformed input, tampering, oversize payload, and key rotation fail safely
**And** no protected payload, decoded position, or raw cursor is disclosed or logged.

**Given** a producer supplies paging evidence
**When** it crosses query contracts and typed or untyped client results
**Then** effective page size, offset or next cursor, total count when known, and nullable `HasMore` remain producer-authored
**And** gateway request paging is never promoted to authoritative result evidence.

**Given** cursor-only paging enters the generic query gateway
**When** validation and downstream routing execute
**Then** the request may reach the responsible handler or projection adapter for domain-specific validation
**And** cursor-plus-offset, negative offset, invalid page size, and oversized cursor inputs are rejected.

**Given** cursor input is rejected
**When** the query surface creates Problem Details and records diagnostics
**Then** it uses the support-safe `query_invalid_page` taxonomy and `invalid-cursor` category
**And** cursor, scope, position, protected payload, and ETag internals remain absent from responses and logs.

**Given** Story 1.5 validation runs
**When** cursor, scope, registration, contract, gateway-client, validation, and Problem Details tests execute in their focused projects
**Then** opacity, compatibility, scope isolation, paging evidence, and safe-failure behavior pass under warnings-as-errors.

### Story 1.6: Projection and Domain Event Consumer Seams

As a domain author,
I want platform seams for projection dispatch and domain-event consumption,
So that I can keep projection and subscription behavior domain-specific while reusing platform plumbing.

**Requirements coverage:** Primary FR7-C2 (domain-event consumer seam). Story 1.18 completes NFR6.

**Architecture constraints:** AD-2 and AD-9; Client remains ASP.NET-free and endpoint mapping remains in the DomainService SDK.

**Dependencies:** Story 1.1.

**Historical reconciliation:** Retained as Story 1.6 and recorded as done. Later stories harden asynchronous dispatch and handler-delivery idempotency without replacing these authoring seams.

**Acceptance Criteria:**

**Given** a domain implements `IDomainProjectionHandler`
**When** the SDK maps `/project`
**Then** projection requests are dispatched to the matching handler
**And** the SDK yields when the application already owns an exact POST-capable `/project` route.

**Given** a domain consumes events from EventStore pub/sub
**When** it registers platform domain-event handlers and maps the domain-event endpoint
**Then** the platform supplies the event envelope, consumer context, handler dispatch, marker-based deduplication, and endpoint mapping
**And** domain code supplies only handler logic and domain-specific options.

**Given** payload aggregate identity validation is configured
**When** an event reaches a consumer
**Then** the configured payload aggregate identity is validated before domain side effects
**And** invalid or duplicate deliveries are classified consistently with at-least-once delivery semantics.

**Given** projection and subscription seam tests execute
**When** dispatch, custom-route yielding, registration, deduplication, cancellation, and endpoint mapping are exercised
**Then** observable behavior matches the public SDK contract
**And** dependency guardrails prove the Client assembly remains independent of ASP.NET hosting packages.

### Story 1.7: Domain Module Hosting Observability

As a platform operator,
I want domain modules to use shared Aspire, telemetry, and health-check conventions,
So that local topology, diagnostics, and health behavior are consistent across every domain.

**Requirements coverage:** Primary FR8.

**Architecture constraints:** AD-2 and AD-13; domain-sensitive telemetry and explicit infrastructure readiness.

**Dependencies:** Story 1.1.

**Historical reconciliation:** Retained as Story 1.7 and recorded as done. This preserves the former hosting-observability work while leaving broad operational telemetry ownership with Epic 7.

**Acceptance Criteria:**

**Given** an AppHost adds a domain module through the public EventStore Aspire extension
**When** the shared or isolated module topology is built
**Then** the domain receives the expected DAPR sidecar, service invocation, and intentionally selected state-store or pub/sub references
**And** isolated modules are not silently granted shared infrastructure access.

**Given** a domain-service host discovers one or more domains
**When** platform diagnostics are registered and a request is admitted
**Then** ActivitySource and Meter names follow the shared domain convention and telemetry resolves by request domain
**And** an unknown or blank domain never emits through another domain's diagnostics.

**Given** a domain explicitly registers the DAPR state-store health check
**When** the dependency probe succeeds or fails
**Then** health reports `Healthy` or `Unhealthy` using the conventional registration name
**And** the probe reveals no state payload or sensitive infrastructure detail.

**Given** a domain-module DAPR sidecar is configured by the Aspire extension
**When** application-health options are inspected
**Then** the platform supplies the canonical health endpoint contract consistently in shared and isolated modes
**And** lower-level explicit configuration remains able to override platform defaults where required.

**Given** Story 1.7 validation runs
**When** `dotnet test tests/Hexalith.EventStore.DomainService.Tests/`, `dotnet test tests/Hexalith.EventStore.AppHost.Tests/`, and the Release build execute
**Then** domain diagnostics, health probes, and Aspire topology tests pass with zero warnings and errors.

### Story 1.8: Sample Domain-Centric Adoption

As a platform maintainer,
I want the Sample domain to be the minimal domain-centric reference,
So that domain authors can see platform SDK adoption without copied hosting or infrastructure.

**Requirements coverage:** Supports primary FR9, NFR14, and UX-DR42.

**Architecture constraints:** AD-1, AD-2, and AD-12; the Sample demonstrates the preferred path while remaining a real executable proof fixture.

**Dependencies:** Stories 1.1, 1.2, 1.5, 1.6, and 1.7.

**Historical reconciliation:** Retained as Story 1.8 and recorded as done. This story owns Sample adoption only; Tenants adoption is preserved separately in Stories 1.9 and 1.10.

**Acceptance Criteria:**

**Given** the Sample domain adopts the canonical host, projection, query, and event-consumer seams
**When** its source and project graph are inspected
**Then** it contains domain behavior, contracts, and intentional demonstration code only
**And** hand-written request routing, operational metadata, ServiceDefaults, Aspire, state-store, cursor, telemetry, health, and direct DAPR plumbing are absent.

**Given** Sample command processing executes
**When** the `counter` domain receives a supported command through SDK discovery
**Then** the domain aggregate handles the command without a parallel legacy `IDomainProcessor`
**And** unknown-command behavior remains owned by the aggregate and SDK contract.

**Given** the Sample UI issues commands and queries
**When** its host boundaries are scanned
**Then** it consumes typed EventStore client seams
**And** it contains no generated or hand-written per-message MVC command or query controllers.

**Given** the isolated Sample module is composed through Aspire
**When** topology and health settings are inspected
**Then** it receives canonical sidecar and liveness behavior without shared state-store or pub/sub access
**And** intentional fault-injection behavior remains explicit and isolated from the normal reference path.

**Given** Story 1.8 validation runs
**When** focused Sample, DomainService, and AppHost tests plus the Release build execute
**Then** aggregate dispatch, query, projection, health, topology, and structural guardrails pass under warnings-as-errors.

### Story 1.9: Tenants Query and Read-Model Adoption

As a Tenants maintainer,
I want Tenants queries and read models to consume EventStore platform seams,
So that tenant RBAC, audit, pagination, and lifecycle behavior remain intact without local platform clones.

**Requirements coverage:** Supports primary FR9; supporting FR4, FR5, FR6, FR36, NFR2, NFR8, and NFR16.

**Architecture constraints:** AD-2, AD-3, AD-12, AD-14, and AD-15; the Tenants repository remains owner-controlled.

**Dependencies:** Stories 1.2, 1.3, and 1.5.

**Historical reconciliation:** Retained as Story 1.9 and recorded as done. The Tenants maintainer-approved completion evidence identifies commit `56c506c18a4c72f5fee1005948f2f9e08c2a8a5b`; no new submodule edit is authorized by this regenerated story.

**Acceptance Criteria:**

**Given** Tenants adopts `IDomainQueryHandler`, `IReadModelStore`, `ReadModelWritePolicy`, and `IQueryCursorCodec`
**When** equivalent local query and read-model infrastructure is removed
**Then** RBAC, audit, cursor scope, paging, ETag, conflicts, and persisted lifecycle behavior remain equivalent
**And** query provenance follows Story 1.2 rather than an ETag-derived alias.

**Given** query provenance is projection-backed, handler-computed, unknown, invalid, or contradictory
**When** Tenants renders membership, global-administrator, audit, or lifecycle state
**Then** authoritative projection evidence is used only for `ProjectionBacked`
**And** every other classification fails closed without presenting current-looking projection state.

**Given** tenant-scoped query and read-model paths execute
**When** persisted reads, optimistic conflicts, invalid cursors, lifecycle precedence, and cross-tenant access are exercised
**Then** tests assert persisted end state, RBAC decisions, audit evidence, and support-safe failures
**And** mock-only interaction proof cannot establish completion.

**Given** completion crosses the Tenants repository boundary
**When** Story 1.9 is marked done
**Then** evidence records the maintainer-approved commit, exact Tenants SHA, accepted scope, source/package mode, and focused validation results
**And** preparing or reviewing evidence alone does not authorize a child commit or parent submodule-pointer mutation.

**Given** Story 1.9 validation runs
**When** the scoped Tenants UI, query, read-model, cursor, RBAC, audit, and production-path suites execute in their recorded source and package modes
**Then** behavior remains equivalent at the accepted SHA and all environment limitations are reported separately from deterministic results.

### Story 1.10: Tenants Projection and Event-Consumer Adoption

As a Tenants maintainer,
I want projections and domain-event consumers to use EventStore platform dispatch and delivery seams,
So that local actor and plumbing removal preserves tenant isolation and delivery correctness.

**Requirements coverage:** Primary FR9; supporting FR7, FR36, NFR2, NFR6, and NFR16.

**Architecture constraints:** AD-2, AD-9, and AD-12; Tenants-specific persisted projection behavior and repository authority remain explicit.

**Dependencies:** Stories 1.3, 1.6, 1.7, and 1.9.

**Historical reconciliation:** Retained as Story 1.10 and recorded as done. The accepted Tenants commit is `c59a13f6dc7699c7ea48b1d4b573c1c0dbf2dbcd`; functional rollback returns to `56c506c18a4c72f5fee1005948f2f9e08c2a8a5b`. This record does not authorize a new child or gitlink mutation.

**Acceptance Criteria:**

**Given** Tenants adopts the named projection and domain-event-consumer seams
**When** equivalent local actors, marker plumbing, telemetry, and health duplication are removed
**Then** domain-specific projection logic, tenant isolation, RBAC, audit, detail/index state, and freshness timestamps remain intact
**And** the bespoke persisted `/project` behavior remains explicit until a platform seam can replace it without semantic loss.

**Given** duplicate, out-of-order, or previously failed delivery reaches the production consumer path
**When** marker acquisition, persistence, and retry execute
**Then** duplicates are idempotent, stale sequences do not corrupt state, and markers advance only after required durable work
**And** a failed save releases the marker so a later delivery can recover successfully.

**Given** one projection or consumer operation fails
**When** retry and recovery run
**Then** successful durable state is neither lost nor falsely reported as failed
**And** partial progress never advances a completion checkpoint beyond durable evidence.

**Given** completion crosses the Tenants repository boundary
**When** Story 1.10 is marked done
**Then** evidence records the maintainer-approved commit, exact SHA, accepted scope, source/package modes, persisted-path tests, and rollback boundary
**And** absence of that authority leaves local infrastructure intact and the story non-complete.

**Given** Story 1.10 validation runs
**When** scoped package- and source-mode projection, event-publication, duplicate/out-of-order, health, real-host HTTP, and persisted-state tests execute
**Then** `/project`, `/query`, operational metadata, recovery, and persisted end-state behavior pass at the accepted SHA.

### Story 1.11: Domain-Module Adoption Guardrails

As a platform maintainer,
I want enforceable domain-module architecture guardrails,
So that Sample, Tenants, and future modules cannot silently reintroduce reusable platform boilerplate.

**Requirements coverage:** Primary FR1; supporting FR9, FR10, and NFR14.

**Architecture constraints:** AD-2, AD-4, and AD-12; scans are bounded, deterministic, and repository-authority aware.

**Dependencies:** Stories 1.1–1.10 provide the platform seams and approved reference exceptions the guardrails enforce.

**Historical reconciliation:** Retained as Story 1.11 and recorded as done. Packaging governance remains separately owned by Story 1.12; broad transitional host wiring and cross-file/computed route analysis remain explicit residual boundaries.

**Acceptance Criteria:**

**Given** initialized domain-module roots are scanned
**When** a module owns a covered reusable AppHost, Aspire, ServiceDefaults, projection/query actor, cursor codec, state-store wrapper, telemetry source, health check, canonical endpoint, or per-message UI controller seam
**Then** the guardrail fails and names the EventStore platform seam that must replace it
**And** domain contracts, handlers, projections, validators, and documented narrow exceptions remain allowed.

**Given** a source scan encounters comments, string literals, qualified types, target-typed construction, grouped routes, local constants, or common receiver forms
**When** prohibited seam detection executes
**Then** matching remains deterministic across the covered C# forms
**And** allowed source text does not become a false-positive substitute for executable behavior.

**Given** a scan reaches a root-declared submodule
**When** it evaluates initialized source
**Then** it remains read-only unless maintainer authority explicitly permits a mutation
**And** it never initializes or updates nested submodules.

**Given** the Sample or Tenants transitional `/project` exception is evaluated
**When** route guardrails run
**Then** only the documented opt-in Sample fault path or Tenants `ProjectionDispatcher` mapping is allowed
**And** unrelated canonical endpoint ownership still fails the guardrail.

**Given** Story 1.11 validation runs
**When** `DomainModuleAuthoringGuardrailTests`, Sample tests, AppHost configuration tests, and read-only initialized-root scans execute
**Then** approved and prohibited fixtures produce stable, support-safe outcomes
**And** deferred broad host-wiring or cross-file route-analysis limits are not misrepresented as completed coverage.

### Story 1.12: DomainService Packaging and Governance

As a release maintainer,
I want the domain-service SDK, service defaults, documentation, and release inventory governed together,
So that the domain-centric model is reusable and difficult to regress.

**Requirements coverage:** Primary FR10.

**Architecture constraints:** AD-1, AD-2, and AD-11; the release manifest is the package inventory authority.

**Dependencies:** Stories 1.1 and 1.11.

**Historical reconciliation:** Retained from former Story 1.12 and recorded as done. Source-architecture guardrails remain Story 1.11; source/package behavioral parity remains Story 1.20 and deployed parity remains Epic 3.

**Acceptance Criteria:**

**Given** EventStore release packages are inventoried
**When** manifest-governance tests evaluate `tools/release-packages.json`
**Then** `Hexalith.EventStore.DomainService` and `Hexalith.EventStore.ServiceDefaults` have unique expected package IDs and project paths and evaluate as packable in Release package mode
**And** active documentation reflects the manifest-driven package inventory without stale package counts.

**Given** release pack and validation scripts execute
**When** a versioned package set is produced
**Then** every manifest package is present exactly as expected
**And** missing or extra `.nupkg` artifacts cause validation to fail before publication.

**Given** a future domain author reads repository instructions and project context
**When** they follow the documented platform model
**Then** canonical hosting, projection, query, read-model, cursor, Aspire, and anti-boilerplate seams are described consistently
**And** generated REST APIs are assigned to dedicated external API hosts rather than interactive UI hosts.

**Given** Story 1.12 validation runs
**When** package-manifest tests, an actual manifest-driven pack, exact output validation, and `dotnet build Hexalith.EventStore.slnx --configuration Release` execute
**Then** the governed package set is reproducible and the build completes with zero warnings and errors.

### Story 1.13: Projection and Query SDK Owner Parity Proof

As an EventStore platform owner,
I want reviewed proof that the projection and query SDK can replace a non-trivial domain's local mechanics,
So that consuming modules delete rollback code only after evidence demonstrates parity.

**Requirements coverage:** Investigative support for FR4, FR5, FR6, FR7, FR9, NFR8, and NFR16; it owns no final capability closure.

**Architecture constraints:** AD-2, AD-12, and the external-authority, boundary-proof, and evidence-state rules.

**Dependencies:** Stories 1.1–1.12 provide the SDK surfaces being assessed.

**Historical reconciliation:** Retained as a completed investigation/proof story. Its `done` status means the assessment and blocked proof packet were completed; it does not claim parity was available. Stories 1.14–1.20 own the identified implementation and authorization gaps.

**Acceptance Criteria:**

**Given** a consuming domain requests projection/query replacement proof
**When** the owner assessment starts
**Then** it records the exact EventStore commit and cites the source and tests for projection handlers, query handlers, read-model storage, write policy, cursor scope, and registration APIs
**And** it distinguishes checked-out source from a maintainer-approved consumable pin.

**Given** each required parity item is evaluated
**When** G3 erasure, G10 batching or an approved equivalent, G6 freshness mapping, duplicate/out-of-order replay, full rebuild equivalence, cursor compatibility, and the intended pin are inspected
**Then** each is classified as `already available`, `additive API/test added`, or `blocked`
**And** claims rely on observable source and test evidence rather than interface names alone.

**Given** any required proof item is unsatisfied
**When** the proof packet is finalized
**Then** its decision is `still blocked`, the missing API or behavior is named precisely, and no consuming migration is authorized
**And** completed investigation status cannot be mistaken for completed platform parity.

**Given** an identified gap needs implementation
**When** follow-up work is defined
**Then** it is assigned to Stories 1.14–1.20 as a generic EventStore capability
**And** consumer-specific domain logic is not added to EventStore.

**Given** every parity item later becomes satisfied
**When** final availability evidence is produced
**Then** it records source paths, test paths, commands/results, approval source, exact SHA, rollback note, limitations, and the `available` decision
**And** each consuming repository must still verify its own pin before deleting local infrastructure.

### Story 1.14: Read-Model and Projection Checkpoint Erasure

As a domain projection maintainer,
I want coordinated erasure of aggregate-owned read models and projection checkpoints,
So that recreating an aggregate identifier does not leave stale projection state that suppresses valid future delivery.

**Requirements coverage:** Primary FR5-C2 (coordinated read-model and checkpoint erasure). Supports FR36; supporting NFR2 and NFR16.

**Architecture constraints:** AD-2, AD-7, AD-8, AD-10, and AD-12; destructive lifecycle work is fail-closed, scoped, resumable, and evidence-backed.

**Dependencies:** Stories 1.3 and 1.13.

**Historical reconciliation:** Retained as Story 1.14 and recorded as done under the human-amended lifecycle contract. Released store/checkpoint interfaces remain unchanged; Redis is resumable-only; caller-listed registered slots are authoritative; no-canonical-writer returns `Unsupported`; and the disclosed in-flight write race and full Aspire cross-replica proof remain tracked follow-ups rather than hidden completion claims.

**Acceptance Criteria:**

**Given** a concrete store opts into `IReadModelConditionalEraser`
**When** a present aggregate-owned value is erased using its internally read current ETag
**Then** the value becomes absent, an already-absent value completes idempotently, and a stale ETag leaves the newer value intact with a conflict outcome
**And** existing implementations of released `IReadModelStore` and checkpoint interfaces remain source- and binary-compatible.

**Given** a GlobalAdministrator requests coordinated erasure
**When** tenant, domain, aggregate, projection, logical slot IDs, and stable operation ID are validated
**Then** the platform derives physical addresses only from registered canonical aggregate-owned slots
**And** raw keys, stores, ETags, legacy/opaque targets, shared indexes, cross-scope targets, and slots without a canonical writer are rejected before mutation.

**Given** an authorized erase begins without an active domain rebuild
**When** its caller-authoritative target manifest is processed
**Then** read-model targets, the aggregate-specific rebuild checkpoint, and the projection-scoped delivery checkpoint are erased in that order with durable progress
**And** operator-wide rebuild state, active indexes, other projections, and other tenants remain unchanged.

**Given** interruption, cancellation, conflict, ambiguous transport failure, or a repeated operation ID
**When** the persisted projection-lifecycle actor processes or resumes the operation
**Then** it reclassifies state, converges from recorded progress, never reports false success, and distinguishes denied, unsupported, active-rebuild, conflict, incomplete, canceled, and unknown outcomes
**And** a different operation ID conflicts while an erase is active.

**Given** the repository Redis/DAPR backend executes coordinated erasure
**When** targets span multiple persisted operations
**Then** the platform uses the durable resumable protocol and never claims transaction rollback or atomic completion from same-store placement or advertised `TRANSACTIONAL` capability
**And** live persisted evidence verifies the supported recovery mechanism.

**Given** tenant A and tenant B contain persisted state
**When** tenant A requests erasure through the authenticated Admin surface
**Then** GlobalAdministrator authorization is enforced before target resolution, tenant B remains unchanged and undisclosed, and ordinary Operators are denied
**And** the public request contains no physical storage coordinates.

**Given** a fresh aggregate identity has a stale projection-scoped delivery checkpoint
**When** authorized erasure completes and the first normal command creates sequence one
**Then** projection state is persisted without checkpoint-drift suppression
**And** the proof never deletes an event stream, snapshot, broker history, backup, audit evidence, shared index, or cryptographic key.

**Given** Story 1.14 validation runs
**When** focused Client, Testing, Server, Admin, DomainService, and live-sidecar persisted-state lanes execute
**Then** compatibility, canonical ownership, tenant isolation, resume behavior, checkpoint recovery, and domain-module guardrails pass
**And** waived Tier-3 and in-flight write-fence limitations remain visibly tracked rather than promoted to evidence.

### Story 1.15: Coordinated Read-Model Batch Writes

As a projection author,
I want coordinated detail and index writes,
So that a projection cannot expose an updated detail model with a missing or inconsistent index entry.

**Requirements coverage:** Primary FR5-C3 (detail/index batch writes) and FR7-C3 (coordinated persistence). Supports FR36, NFR7 and NFR16.

**Architecture constraints:** AD-2, AD-7, AD-8, and AD-12; batching is additive, same-component, and truthfully qualified by backend evidence.

**Dependencies:** Stories 1.3 and 1.13.

**Historical reconciliation:** Retained as Story 1.15 and recorded as done. Its Tier-3 live-sidecar lane was initially environment-blocked and correctly hard-gated production wiring; Story 1.17 later executed that batch lane successfully as part of its 34/34 live-sidecar evidence. The earlier deterministic results are still not misrepresented as the persisted proof.

**Acceptance Criteria:**

**Given** one projection delivery creates a bounded same-store batch
**When** `IReadModelBatchStore` validates the immutable manifest
**Then** every ordered write or delete preserves key, value or deletion intent, type, concurrency input, and canonical bytes
**And** empty, duplicate-key, mixed-store, invalid-identity, invalid-ETag, or configured-limit violations fail before state access while existing single-key APIs remain compatible.

**Given** a store is explicitly configured and live-qualified as transaction-safe
**When** a batch executes through the transaction-qualified profile
**Then** one ordered transaction carries logical operations and completion evidence and success requires persisted read-back verification
**And** same-store placement, DAPR capability metadata, or a void SDK response alone never qualifies the backend.

**Given** a store uses the default resumable profile
**When** execution is interrupted between operations
**Then** uncommitted candidates remain invisible through the platform read seam until the commit marker is durable
**And** retry with the same identity reconciles marker and envelope state without describing partial persistence as atomic or complete.

**Given** failure, optimistic conflict, cancellation, timeout, or ambiguous transport outcome occurs after possible dispatch
**When** execution returns
**Then** bounded caller-token-independent reconciliation produces `Completed`, `AlreadyCompleted`, `Conflict`, `Incomplete`, or `Indeterminate` as supported by evidence
**And** it never treats cancellation as rollback or independently retries detail and index values.

**Given** a stable batch identity is retried
**When** its versioned canonical fingerprint matches a terminal receipt
**Then** the result is idempotent already-completed success without reapplication
**And** reuse of the identity with a different ordered manifest fails before new logical mutation.

**Given** a batch reports completed success
**When** state is inspected through the configured platform seam
**Then** every detail/index operation and terminal receipt has the required durable logical state
**And** delivery and rebuild checkpoints remain unchanged because their advancement belongs to later dispatch stories.

**Given** deterministic fake and DAPR-adapter tests execute
**When** success, conflict, duplicate identity, cancellation, ambiguity, abort, compaction, and injected partial failure are exercised
**Then** both implementations expose equivalent observable outcomes and inspect stored values, envelopes, receipts, and unchanged checkpoints
**And** recorder calls are treated only as request-shape evidence.

**Given** production wiring depends on persisted backend semantics
**When** the Tier-3 batch live-sidecar lane executes in a suitable environment
**Then** Redis detail, index, envelope/receipt, cancellation, recovery, and unchanged-checkpoint end states are inspected directly before wiring is authorized
**And** Story 1.17's later successful execution closes the originally recorded environment gate without rewriting its historical blocker.

### Story 1.16: Complete Projection Freshness Lifecycle

As a projection and query consumer,
I want a complete, provenance-safe projection lifecycle contract,
So that operational states are not collapsed into a stale Boolean or inferred from an ETag.

**Requirements coverage:** Primary FR4-C5 for lifecycle representation and transport. Supports FR4-C2 and FR4-C6 with route-specific lifecycle checks, as well as FR36, NFR8, NFR15, UX-DR20, UX-DR21, UX-DR25, UX-DR26, and UX-DR31.

**Architecture constraints:** AD-8, AD-12, AD-14, and AD-15; lifecycle is explicit evidence transported only with authoritative projection provenance.

**Dependencies:** Stories 1.2 and 1.14.

**Historical reconciliation:** Retained as Story 1.16 and recorded as done. Corrected runtime `fa2d1c9910f8976553adb33dcdb1c9ff2ea75594` received durable reviewer approval from `jpiquot`; the documented erase-query visibility limitation remains separately tracked.

**Acceptance Criteria:**

**Given** the public lifecycle contract is serialized or deserialized
**When** exact or unsafe wire input is processed
**Then** stable values `Unknown = 0`, `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly` round-trip by exact canonical name
**And** missing, null, numeric, case-variant, object, array, or unknown input fails safely to `Unknown` without changing released constructor or enum compatibility.

**Given** persisted freshness or explicit operational evidence exists
**When** lifecycle is classified
**Then** current/aging timestamps map to `Current`, stale timestamps map to `Stale`, and directly observed rebuild, degraded dependency, unavailable storage, or local fallback evidence maps to its explicit state
**And** lifecycle is never inferred from ETag, HTTP success, payload fields, SignalR, `IsStale`, or `IsDegraded`.

**Given** query route provenance is known
**When** lifecycle crosses routers, controller, clients, generated REST, or testing fakes
**Then** only `ProjectionBacked` may retain a non-unknown authoritative lifecycle
**And** handler-computed, missing, invalid, cached, or contradictory evidence normalizes to `Unknown` without discarding unrelated safe metadata.

**Given** lifecycle is projected into legacy compatibility fields
**When** old consumers inspect `IsStale` and `IsDegraded`
**Then** `Current` may produce `IsStale=false`, `Stale` may produce `IsStale=true`, and other states do not fabricate stale/current evidence
**And** compatibility Booleans never create a lifecycle state.

**Given** a projection-backed `200` or bodyless `304` is returned
**When** lifecycle metadata and `X-Hexalith-Projection-Lifecycle` are reconciled
**Then** one exact bounded canonical value is preserved when authoritative
**And** missing, duplicate, invalid, mismatched, unknown, or non-projection headers fail closed.

**Given** consumer authorization and each lifecycle/provenance combination are evaluated
**When** the default EventStore mutation policy runs
**Then** only otherwise-authorized, projection-backed `Current` permits mutation
**And** `LocalOnly` never counts as projection-confirmed success.

**Given** persisted lifecycle may change while a query executes
**When** the query router checks the lifecycle epoch and retries for coherence
**Then** a monotonic persisted epoch prevents an absent-idle ABA from validating stale payload
**And** cancellation propagates while persistent lifecycle-store failure fails closed without executing every successful query twice.

**Given** Story 1.16 validation runs
**When** focused Contracts, Client, QueryRouting, Server, generator, Sample, Testing, and exact-runtime live-sidecar lanes execute
**Then** serialization, provenance gating, cache invalidation, lifecycle policy, persisted propagation, and compatibility pass under warnings-as-errors.

### Story 1.17: Asynchronous Multi-Projection Dispatch

As a domain projection author,
I want asynchronous named projection handlers with one-to-many dispatch,
So that one domain can durably maintain detail and index projections through platform seams.

**Requirements coverage:** Primary FR7-C1 (named asynchronous projections) and NFR12. Supports FR36, NFR7 and NFR16.

**Architecture constraints:** AD-2, AD-7, AD-8, AD-12, AD-19, and AD-20; dispatch identity, route catalogs, outcomes, retries, and checkpoint advancement are explicit platform contracts.

**Dependencies:** Stories 1.6, 1.14, 1.15, and 1.16.

**Historical reconciliation:** Retained as Story 1.17 and recorded as done. The implementation preserves legacy v1 behavior, adds the versioned v2 path, incorporates 27 follow-up review patches, and records 34/34 live-sidecar tests including the previously gated Story 1.15 batch evidence.

**Acceptance Criteria:**

**Given** a named projection handler performs persistence
**When** it handles a request
**Then** `IAsyncDomainProjectionHandler` is asynchronous and cancellation-aware, receives the stable dispatch identity, and may await read-model stores, write policy, or coordinated batches
**And** completion is reported only after required durable work finishes and production awaits use `ConfigureAwait(false)`.

**Given** named handlers and operational metadata are registered
**When** the route catalog is validated and published
**Then** handlers are uniquely keyed by canonical `(Domain, ProjectionType)`, multiple projection types may share a domain, duplicate pairs fail deterministically, and observable routes use ordinal order
**And** one immutable catalog snapshot binds exact routes, app ID, service version, capability, and fingerprint to persisted indexes and runtime dispatch.

**Given** normal delivery selects named persistence routes
**When** pre-persistence admission runs
**Then** each projection passes projection-scoped checkpoint drift and lifecycle admission before remote invocation
**And** the v2 request contains only admitted projection names, the stable event-derived dispatch ID, and the exact catalog fingerprint.

**Given** `/project/v2` dispatches one request to multiple handlers
**When** handler results are normalized
**Then** the version-2 response contains one bounded, ordinal outcome for every admitted route using the closed `Completed`, `AlreadyCompleted`, `Retryable`, `Indeterminate`, or `Failed` status
**And** unexpected non-cancellation exceptions become support-safe `Indeterminate` outcomes while request cancellation propagates without fabricated results.

**Given** one handler completes durably and a sibling fails or remains uncertain
**When** the server reconciles outcomes
**Then** only the successful projection may complete any required legacy actor write and advance its own checkpoint
**And** retryable, indeterminate, failed, missing, duplicate, unrequested, malformed, or transport-interrupted outcomes advance no checkpoint.

**Given** immediate-mode partial work remains incomplete
**When** the durable retry scheduler and hosted worker run
**Then** payload-free sharded work records reload history through the recorded head, verify its message identity, reuse the dispatch ID and catalog fingerprint, and converge completed siblings idempotently
**And** terminal or exhausted work remains bounded and operator-visible rather than being acknowledged as success.

**Given** legacy synchronous consumers or rebuilds remain
**When** the additive v2 contract ships
**Then** the v1 `/project` request/response and explicitly mapped compatibility paths remain unchanged
**And** named persistence handlers are not invoked from the legacy paged rebuild path until Story 1.19 supplies safe staging and replay semantics.

**Given** Story 1.17 validation runs
**When** Contracts, Client, DomainService, AppHost, Server, and live DAPR/Redis lanes execute
**Then** deterministic fan-out, compatibility, partial failure, retry recreation, persisted detail/index state, durable receipts, independent checkpoints, and idempotent convergence pass under warnings-as-errors
**And** runtime versions and post-test process cleanup are recorded.

### Story 1.18: Projection-Handler Delivery Idempotency

As an operator,
I want projection delivery to be duplicate-safe and order-safe through the real handler path,
So that at-least-once unordered delivery cannot corrupt detail or index state.

**Requirements coverage:** Primary NFR6 and FR7-C4 (duplicate and out-of-order delivery). Supports FR36, NFR7 and NFR16.

**Architecture constraints:** AD-7, AD-8, AD-10, AD-12, AD-19, and AD-20; persisted projection-scoped identity and conditional state transitions are authoritative.

**Dependencies:** Stories 1.14, 1.15, and 1.17.

**Historical reconciliation:** Retained as Story 1.18 and recorded as done. It evolves the scoped checkpoint into the version-2 delivery-state contract, preserves released interfaces and the frozen v2 dispatch envelope, and records the completed real DAPR/Redis evidence and maintenance-cutover runbook.

**Acceptance Criteria:**

**Given** a named projection delivery is admitted
**When** its identity is validated and persisted
**Then** delivery state is scoped by tenant, domain, aggregate, and projection type, duplicate identity uses the persisted EventStore `MessageId`, and sequences must be positive, strictly increasing, and contiguous within that aggregate stream
**And** sequence is never interpreted as global order or substituted for a missing message identity.

**Given** the same completed or active delivery appears again
**When** admission examines the versioned delivery row
**Then** a completed exact identity is an idempotent no-op, an active exact identity is coalesced/deferred, and no handler or batch is invoked twice
**And** a reclaimed expired reservation uses a higher fencing token and the same dispatch identity so an older attempt cannot finalize newer work.

**Given** a lower sequence, future gap, or conflicting sequence/message/content arrives
**When** retained receipt and prefix-fingerprint evidence is evaluated
**Then** an exact retained duplicate is ignored safely, a gap stays retryable without checkpoint advancement, and identity/content conflict fails without handler, read-model, marker, retry, or checkpoint mutation
**And** malformed or reversed event arrays are not sorted into apparent validity.

**Given** a handler requires coordinated detail and index persistence
**When** delivery completes or resumes after ambiguity
**Then** only proven `Completed` or `AlreadyCompleted` durable work may atomically replace the reservation, advance the contiguous sequence/checkpoint, and add bounded completion evidence
**And** crash, cancellation, conflict, or lost response reuses the same stable batch/dispatch identity and converges without reapplying logical writes.

**Given** retained completion history exceeds its configured bound
**When** deterministic compaction runs
**Then** the latest receipts, first-retained sequence, and cumulative prefix fingerprint preserve the proof horizon
**And** an old delivery outside provable evidence enters the authenticated reconciliation/rebuild-required path instead of being silently applied.

**Given** existing sequence-only rows must enter writer protocol version 2
**When** operators perform the maintenance cutover
**Then** old writers are quiesced, state is backed up, authoritative history is used for reconciliation, and readiness activates only after the durable protocol marker is committed
**And** mixed writers, downgrade overwrite, missing identity, or schema regression fail closed rather than inventing delivery receipts.

**Given** tenant-scoped reconciliation or lifecycle erasure is requested
**When** authorization and mutation execute
**Then** exact tenant/scope authority and attributable operator evidence are established before persisted access
**And** per-scope reconciliation state is included in erasure ordering while the store-global writer-protocol marker remains protected control-plane state.

**Given** Story 1.18 validation runs
**When** in-order, completed duplicate, active duplicate, reverse trigger, gap then missing event, partial failure retry, identity/content conflict, cutover, downgrade, and reconciliation scenarios traverse production orchestration, `/project/v2`, handlers, batch store, and Redis
**Then** persisted detail, index, batch receipt, delivery row, lifecycle, retry work, and checkpoint state match the single in-order baseline
**And** Release and complete live-sidecar lanes pass with no new warnings, errors, or leaked processes.

### Story 1.19: Correct Paged Rebuild and Replay Equivalence

As an operator,
I want paged projection rebuilds to be replay-equivalent,
So that rebuilding a long stream cannot replace correct state with a partial-page model.

**Requirements coverage:** Primary NFR8 and FR7-C5 (paged rebuild equivalence). Supports FR33, FR36, NFR7 and NFR16.

**Architecture constraints:** AD-2, AD-5–AD-8, AD-12–AD-15, AD-19, and AD-20; pages are bounded transport units, never complete-state claims.

**Dependencies:** Stories 1.14–1.18.

**Historical reconciliation:** Retained as Story 1.19 and recorded as done. The reissued review preserved the former Story 1.14 implementation history, patched all 13 in-scope findings, approved real DAPR/Redis equivalence evidence, and leaves only the pre-existing erase/unknown query-visibility policy deferred.

**Acceptance Criteria:**

**Given** a projection handler participates in rebuild
**When** its contract is inspected
**Then** it declares full-replay or incremental semantics, a full-replay handler receives the complete required prefix, and an incremental handler receives prior staged state plus a contiguous page
**And** no page is ever represented as the complete stream.

**Given** a paged rebuild begins
**When** its target and required projection routes are admitted
**Then** the operation durably freezes the initial stream head, acquires every required lifecycle fence, and holds actor, detail, index, freshness, and checkpoint candidates outside the live view
**And** the last complete live model remains visible until promotion succeeds.

**Given** the frozen stream contains multiple pages
**When** the orchestrator reads through the configured boundary
**Then** pages start at sequence one, remain ordered, contiguous, duplicate-free, and bounded by the frozen head or `toPosition`
**And** incremental count and serialized-byte ceilings fail with `rebuild_prefix_safety_limit_exceeded` before an oversized complete prefix is materialized.

**Given** all legacy and named projection candidates are prepared
**When** durable promotion executes
**Then** one marker-gated visibility boundary publishes coordinated named read models, legacy actor state, freshness/version state, and rebuild checkpoints only after every required route completes
**And** each promoted output and persisted freshness version is read back before checkpoint advancement or success is reported.

**Given** cancellation, preemption, crash, handler failure, malformed result, storage failure, or later-page read failure occurs
**When** terminalization or resume runs
**Then** live state remains intact, staged candidates are reconciled or discarded, lifecycle leases are released or recoverably retained, and progress resumes from a durable safe boundary
**And** page-read progress is never reported as projection completion.

**Given** lifecycle-aware queries execute during rebuild
**When** authoritative persisted lifecycle is observed
**Then** projection-backed results report `Rebuilding` until durable promotion and transition only through a version-coherent completion state
**And** unavailable lifecycle evidence fails closed without leaking stale current/fresh metadata.

**Given** replay-equivalence evidence is produced
**When** streams larger than two pages plus empty, exact-boundary, bounded-position, cancellation, failure, and resume cases pass through the production orchestrator, rebuild endpoint, batch store, and persisted backend
**Then** actor, detail, index, freshness versions, lifecycle, and rebuild checkpoints are semantically equal to canonical replay through the same position
**And** mock calls, status codes, or aggregate-only replay do not satisfy the proof.

**Given** later Stories 6.3 and 6.4 optimize projection cost
**When** they replace complete-prefix reconstruction or paging mechanics
**Then** they preserve this duplicate, gap, staging, promotion, lifecycle, and replay-equivalence baseline
**And** correctness limits and failure modes remain explicit.

### Story 1.20: Owner-Approved Parity Closure and Runtime Pin

As an EventStore platform owner,
I want a reviewed parity-closure packet tied to exact source and package identities,
So that consumer migration resumes only against capabilities that are implemented, verified, and approved.

**Requirements coverage:** Primary FR36-C1 (source/package parity) and NFR16; supporting NFR12.

**Architecture constraints:** AD-7, AD-8, AD-11, AD-12, AD-14, AD-15, AD-19, AD-20, and AD-22; evidence, artifact identities, authority, and mutation state remain distinct.

**Dependencies:** Story 1.2 and Stories 1.14–1.19.

**Historical reconciliation:** Retained as Story 1.20 and recorded as done with final decision `available`. The approved/tested runtime is `fa2d1c9910f8976553adb33dcdb1c9ff2ea75594`; documentation evidence commit is `21997d1974c4bc7022c77a5065edd9d327435c97`; named EventStore and release-owner approvals were issued by `jpiquot` on 2026-08-01. This closes source/package parity only; deployed-runtime parity remains the backward-only Epic 3 sequence.

**Acceptance Criteria:**

**Given** parity closure begins
**When** prerequisites and review authority are revalidated
**Then** Story 1.2 and Stories 1.14–1.19 are complete and reviewed, Story 1.16 has its exact-runtime follow-up approval, and every compatibility decision and accepted limitation is recorded
**And** stale status text or historical blocked packets cannot substitute for current evidence.

**Given** the final capability matrix is evaluated
**When** erasure, batching, lifecycle/provenance, duplicate/out-of-order delivery, rebuild equivalence, cursor compatibility, asynchronous persistence, multiple projections per domain, and cross-cutting compatibility are classified
**Then** every row is exactly `available` or the overall decision remains `still blocked`
**And** no partial migration authority is possible.

**Given** a candidate runtime is selected
**When** exact-SHA gates execute from a clean detached checkout
**Then** the same 40-hex source commit is present before and after all build, test, persisted-path, package, and container gates and satisfies the exact AD-11 security baseline
**And** mock-only, HTTP-only, dirty-tree, mismatched-runtime, unexpected-skip, or failed production-path evidence cannot close a row.

**Given** release identities are frozen under AD-22
**When** package and container artifacts are validated
**Then** all 14 approved NuGet packages share exact version `999.1.20-proof.fa2d1c9910f8` with byte-level SHA-256 evidence
**And** `registry.hexalith.com/eventstore@sha256:523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87` resolves to exactly `linux/amd64` and `linux/arm64` and maps back to the tested source SHA.

**Given** exact-SHA evidence and artifact identities exist
**When** the closure packet is reviewed
**Then** the hybrid evidence manifest, WORM-retained raw bundle, approval subject, limitations, rollback guidance, and durable EventStore/release-owner sources are independently hash-bound
**And** evidence preparation or publication authority never substitutes for owner approval of consumer migration.

**Given** evidence commit A, pointer-only commit B, and authorizing commit C are created
**When** the executable ancestry and mutation-boundary verifier runs
**Then** A is the evidence-only child of the tested runtime, B changes only the documentation pointer to A, and C changes only the verified decision, migration, story, Epic, and tracker fields
**And** any identity, ancestry, file-mode, evidence, approval, or prerequisite mismatch retains the fail-closed state.

**Given** the named EventStore and release owners approve the exact evidence subject
**When** authorizing commit C passes every gate
**Then** the packet records `final_decision: available` and `authorize_consumer_migration: true`
**And** the approved source SHA, package hashes, container digest, accepted limitations, and rollback boundary remain immutable inputs to consumer verification.

**Given** a consumer such as Parties evaluates the handoff
**When** it chooses source, package, or container consumption
**Then** it verifies its gitlink and checkout or exact package/container identities against the approved packet before deleting rollback infrastructure
**And** EventStore approval does not itself modify the consumer repository, change its pin, or authorize deployed-runtime parity claims.

### Story 1.21: Frozen Story 1.20 Evidence Integrity Repair

As an EventStore evidence owner,
I want the three SDK-token-sweep drifts repaired under explicit predecessor authority,
So that each frozen Story 1.20 critical manifest again verifies without granting Story 3.13 authority over Epic 1 evidence.

**Classification:** Post-closure Epic 1 evidence maintenance. This backlog story does not reopen Story 1.20, Epic 1, or any completed capability decision.

**Requirements coverage:** No new FR or NFR capability ownership. This story preserves the integrity of Story 1.20's completed FR36/NFR16 evidence.

**Architecture constraints:** AD-12 and AD-22. Frozen evidence bytes, package availability, approval state, and capability availability remain distinct; repair authority is exact-file and predecessor-byte scoped.

**Dependencies:** Completed Story 1.20 and introducing commit `089369bb`. Story 3.13 is evidence for discovery only and has no authority to execute this repair.

**Authority and status:** Approved as backlog maintenance by the 2026-08-12 Correct Course proposal. Implementation requires a separate EventStore evidence-owner authorization bound to the exact repair diff and Test Architect verification.

**Acceptance Criteria:**

**Given** the SDK-token sweep in commit `089369bb` introduced the known drift
**When** repair inputs are resolved before any write
**Then** each exact pre-sweep Git blob is pinned for the affected files
**And** missing, ambiguous, or non-predecessor bytes halt the repair.

**Given** the three affected evidence trees are inspected
**When** repair scope is calculated
**Then** it contains only the `environment.txt` file under each of `38f85086fc2513e06fe85482dfade96578d649e5`, `4983299103bfa5bbbd40e695767eb5ddbc1369d5`, and `ec0d35a082bcc70b090afa1c1544306008d767da`
**And** any broader difference halts the story.

**Given** exact predecessor blobs and exact-file scope are proven
**When** the evidence repair executes under its own authority record
**Then** the three files are restored byte-for-byte from their pre-sweep versions rather than normalized to the current SDK
**And** no other predecessor evidence, package, source, release, registry, runtime, consumer, or submodule state changes.

**Given** the three exact files have been restored
**When** integrity verification runs
**Then** every entry in each affected `critical-evidence-sha256.txt` manifest verifies
**And** a focused guardrail detects any future byte drift in the frozen evidence set.

**Given** proof-package evidence is evaluated separately
**When** each affected `nuget-sha256.txt` manifest is checked
**Then** its result is verified and reported independently from content integrity
**And** missing proof archives remain unrecoverable and are never relabeled as corruption, restored, rebuilt, or inferred.

**Given** completion is requested
**When** the exact repair diff and verification packet are reviewed
**Then** EventStore evidence-owner authorization and Test Architect verification bind to that exact subject
**And** Story 1.20's decision, approved identities, consumer authorization, and Epic 1 status remain unchanged.

## Epic 2: API and UI Developers Get Safe Integration Surfaces

Developers can expose typed external REST APIs and build interactive clients through supported gateway contracts while preserving metadata, scoping, and projection truth.

### Story 2.1: REST Contract Seam for Command and Query Messages

As a domain contract author,
I want command and query messages to declare their generated REST surface explicitly,
So that external API hosts can generate typed endpoints without convention-only discovery or copied contract types.

**Requirements coverage:** Sole primary FR11. Stories 2.4 and later apply this seam as supporting coverage and cannot close FR11.

**Architecture constraints:** AD-3 and AD-4; contract metadata is explicit and generated controllers remain external-host concerns.

**Dependencies:** Epic 1's released Contracts and gateway seams; no other Epic 2 story is required.

**Historical reconciliation:** Retained as Story 2.1 and recorded as done. Public command/query shapes remain compatible; later controller emission and host adoption remain Stories 2.2–2.6.

**Acceptance Criteria:**

**Given** a command is intended for generated REST exposure
**When** it implements `ICommandContract`
**Then** static `Domain` and `CommandType` plus instance `AggregateId` remain accessible through compile-time and interface-constrained use
**And** existing command identity rules and released member names remain unchanged.

**Given** an existing query contract is used
**When** `IQueryContract` metadata is read
**Then** static query type, domain, and projection type behavior remains backward compatible
**And** no command-seam addition changes the query contract's released shape.

**Given** a command or query declares `RestRouteAttribute`
**When** verb, route template, and optional API scope are read
**Then** verb and template are preserved and optional scope is trimmed or normalized to null
**And** only contract-layer-owned invalid metadata is rejected, leaving route-shape validation to the generator.

**Given** an external API host applies assembly-level `RestApiAttribute`
**When** route prefix, tag, and tenant-source behavior are supplied
**Then** the generator receives stable route and tenant options plus a trimmed or null optional tag
**And** the same contract assembly remains reusable by the domain service, API host, and interactive UI metadata consumers.

**Given** `RestQueryBindingAttribute` supplies aggregate or entity binding metadata
**When** constant, route, none, unsupported, or missing-value combinations are validated
**Then** supported values are preserved and invalid aggregate-source or required-value cases fail deterministically
**And** attribute usage remains class-only, non-multiple, and non-inherited.

**Given** Story 2.1 validation runs
**When** Contracts tests, focused generator normalization regressions, and the Release build execute
**Then** marker behavior, route metadata, tenant source, tag/scope normalization, binding validation, and compatibility pass with zero warnings and errors.

### Story 2.2: REST API Generator Discovery and Controller Emission

As an external API host developer,
I want a Roslyn generator to emit typed REST controllers from domain contracts,
So that external applications get OpenAPI-visible endpoints without hand-written per-message controllers.

**Requirements coverage:** Primary ownership of FR12's generator discovery, controller-emission, gateway-delegation, and query-metadata-header slice; supports UX-DR42 and the shared query-evidence presentation boundary. Story 2.9 supplies the historical absolute-or-absent link behavior. Story 2.15 owns the current status-link identity requirements, FR12-C3 and FR12-C4.

**Architecture constraints:** AD-3, AD-4, AD-14, and AD-17; emitted controllers use only the gateway client and support-safe HTTP contracts.

**Dependencies:** Story 2.1 and Epic 1's gateway metadata contracts.

**Historical reconciliation:** Retained as Story 2.2 and recorded as done. Its deliberate follow-up-review disposition is accepted; later command-location and provenance-consumption hardening remain Stories 2.9 and 2.11.

**Acceptance Criteria:**

**Given** an external API host references the generator as an analyzer and opts in with `RestApiAttribute`
**When** compilation contains source or referenced command/query contracts
**Then** controllers are emitted for source contracts using the preserved convention fallback and for referenced contracts only when `ApiScope` exactly matches the host tag
**And** non-marker types, blank/mismatched referenced scopes, and tagless broad fallback are excluded.

**Given** a generated command endpoint receives a valid body and matching route values
**When** the action executes
**Then** it creates the gateway request with a sortable ULID message identity, serializes the unchanged payload, and calls `SubmitCommandAsync` once
**And** null bodies or route/body aggregate mismatches return support-safe `400 application/problem+json` before a gateway call.

**Given** a generated query endpoint receives a successful gateway result
**When** it returns `200` or bodyless `304`
**Then** it returns the raw payload or empty body and forwards only present, bounded protocol metadata such as strong ETag, version, served-at, stale/degraded state, warnings, and paging evidence
**And** it never derives projection-confirmed state from payload fields or opaque validators.

**Given** not-modified metadata lacks a trustworthy strong ETag
**When** the generated query action evaluates the result
**Then** it returns a documented support-safe gateway failure rather than an invalid `304`
**And** weak, malformed, whitespace-bearing, oversized, or quote-corrupted validators are not emitted.

**Given** the gateway raises a command or query failure
**When** generated problem mapping runs
**Then** status is normalized to the action's documented error set, `Retry-After` is emitted only when syntactically valid, bounded, and applicable, and permitted validation/problem extensions remain bounded
**And** tokens, stack traces, payloads, cursor contents, ETag internals, unsafe display text, control characters, and arbitrary warning codes are omitted.

**Given** generated OpenAPI and source output are inspected
**When** generator tests compile and invoke the emitted controllers
**Then** documented Problem Details responses, nullability, file-scoped namespaces, `ConfigureAwait(false)`, deterministic output, and gateway-only dependencies are present
**And** DAPR, MediatR, domain handlers, actors, and state stores are absent from generated controllers.

**Given** Story 2.2 validation runs
**When** generator discovery, source emission, runtime-controller, Contracts compatibility, and package-mode Release build lanes execute
**Then** accepted behavior passes under warnings-as-errors and remaining generator-hardening items stay explicitly deferred.

### Story 2.3: Sample External API Host Proof

As an external application developer,
I want the Sample domain to expose generated REST endpoints through a dedicated API host,
So that I can see the intended integration pattern without coupling it to the interactive Sample UI.

**Requirements coverage:** Sole primary FR13 and primary FR14; supports NFR14 and UX-DR42. FR13's external-host boundary rule is established and proved here once for every module; Stories 2.5 and 2.6 apply it as supporting coverage.

**Architecture constraints:** AD-3, AD-4, and AD-18; external API, interactive UI, and domain-service hosts retain distinct responsibilities.

**Dependencies:** Stories 2.1 and 2.2.

**Historical reconciliation:** Retained as Story 2.3 and recorded as done with deliberate follow-up-review acceptance. Story 2.9 supplied the absolute-or-absent link behavior, and Story 2.10 supplied the outbound DAPR header policy. Story 2.15 owns the current status-link identity requirements. The Tier-1 proof covered no live Aspire run.

**Acceptance Criteria:**

**Given** Sample command and query contracts are shared between hosts
**When** the project graph is inspected
**Then** the domain service, `Sample.Api`, and `Sample.BlazorUI` reference the same compiled `Sample.Contracts` identities
**And** no contract is compile-linked into another host as a duplicate type.

**Given** the dedicated `Sample.Api` host is compiled
**When** generator and host metadata are inspected
**Then** the generated Counter controller is the complete API controller set, exposes the expected authorized query and command actions under `api/{tenant}/counter`, and depends only on `IEventStoreGatewayClient`
**And** the API host references contracts, client, service defaults, and generator—not the domain implementation or interactive UI.

**Given** generated Sample query and command routes execute through the in-process host
**When** authenticated and unauthenticated requests exercise `200`, `304`, accepted commands, null bodies, route/body mismatches, or gateway failures
**Then** routing, model binding, auth middleware, cancellation, gateway request identity, metadata headers, empty not-modified responses, and support-safe problems match the generated contract
**And** gateway calls occur exactly once only for valid requests.

**Given** Sample API or Blazor UI resolves its local DAPR HTTP endpoint
**When** endpoint and port environment values are blank, padded, malformed, credential-bearing, path-bearing, or out of range
**Then** blank values normalize to the supported fallback and valid origins/ports normalize deterministically
**And** unsafe nonblank configuration fails early with an explicit configuration error.

**Given** the Sample domain service and Blazor UI are scanned
**When** architecture guardrails run
**Then** neither contains generator analyzers, REST API assembly opt-in, MVC registration/mapping, minimal command/query endpoints, or controller types
**And** the Blazor UI consumes EventStore client libraries directly without referencing `Sample.Api` or the domain implementation.

**Given** AppHost and DAPR access-control configuration is inspected
**When** `sample-api` topology is validated
**Then** gateway credentials and exactly scoped allowed POST operations are present without duplicate policy blocks
**And** the structural proof does not overstate self-hosted caller-identity enforcement.

**Given** Story 2.3 validation runs
**When** Sample, AppHost, DomainService, and package-mode Release lanes execute
**Then** compiled-controller, host-boundary, auth, handler-chain, topology, and configuration evidence passes under warnings-as-errors
**And** absence of a live Aspire topology is recorded separately from the green Tier-1 proof.

### Story 2.4: Tenants REST Contract Metadata and Routes

As a Tenants contract maintainer,
I want command and query contracts to declare the external REST surface,
So that generated tenant APIs remain stable without duplicating controller logic.

**Requirements coverage:** Primary ownership of FR15's Tenants contract-metadata and route slice; supporting FR11 and NFR13. Primary FR11 ownership stays with Story 2.1, which defines the seam this story applies.

**Architecture constraints:** AD-4, AD-10, and AD-12; contract identity is explicit and the Tenants repository remains owner-controlled.

**Dependencies:** Stories 2.1 and 2.2.

**Historical reconciliation:** Retained as Story 2.4 and recorded as done. Maintainer-approved implementation commit is `f3844d34e314b96b7e5caf63aee2c5a5f2cbcf6a`; accepted final Tenants SHA is `80d23613612088a0c3fee23eb149f34ce08e9729`. This story owns contract metadata and diagnostics only; host composition remains Story 2.5.

**Acceptance Criteria:**

**Given** a Tenants command or query is externally exposed
**When** its compiled contract metadata is inspected
**Then** HTTP verb, route template, system-tenant source, aggregate/entity binding, and API scope are explicit
**And** tenant detail, tenant users, user tenants, global administrators, and audit routes remain unambiguous.

**Given** referenced Tenants contracts are processed by the generator
**When** the target API scope matches or differs
**Then** only exact matching contract identities contribute actions
**And** no convention or runtime fallback invents a referenced route.

**Given** invalid, unsupported, or duplicate Tenants route metadata exists
**When** generator diagnostics execute
**Then** compilation fails with deterministic bounded diagnostics that identify the conflicting contract boundary
**And** tenant data, payloads, tokens, or other sensitive values are absent from diagnostic text.

**Given** contract identities are consumed in package and source modes
**When** the evaluated project graph and generated output are compared
**Then** both modes compile the intended Tenants contract assembly against the corresponding REST generator identity
**And** test-only source analyzer substitution cannot silently validate behavior different from the shipped package graph.

**Given** Story 2.4 completion crosses the Tenants repository boundary
**When** evidence is accepted
**Then** it records the maintainer-approved commit chain, exact final SHA, accepted route/verb/tenant/entity/API-scope boundary, and focused results
**And** the record does not independently authorize a later Tenants source or parent gitlink mutation.

**Given** Story 2.4 validation runs
**When** Tenants Contracts and generated-controller diagnostics/output tests execute against the accepted SHA
**Then** route identity, invalid/duplicate diagnostics, package/source parity, and compilation pass under the applicable warnings-as-errors policy.

### Story 2.5: Dedicated External Tenants API Host

As an external tenant-management integrator,
I want generated Tenants controllers in one dedicated external API host,
So that gateway policy remains the front door and domain/UI hosts expose no per-message API surface.

**Requirements coverage:** Primary ownership of FR15's dedicated external Tenants API-host slice; supporting FR13, NFR2, NFR14, and UX-DR42. Primary FR13 ownership stays with Story 2.3, which establishes and proves the external-host boundary.

**Architecture constraints:** AD-3, AD-4, AD-10, and AD-18; inbound auth stays host-owned while platform routing headers are authoritative.

**Dependencies:** Stories 2.2 and 2.4.

**Historical reconciliation:** Retained as Story 2.5 and recorded as done. Accepted Tenants patch is `846f988a5f2fe1bce2e4fdb5a42b7c1c63ba61ae`; accepted final SHA is `6cc9eb3a44f45417aac76d7def9daba7544cd2fa`, with only a reviewed benign launch-profile delta affecting the API host after the patch.

**Acceptance Criteria:**

**Given** `Hexalith.Tenants.Api` references Tenants contracts and the EventStore generator
**When** its evaluated project graph and compiled assembly are inspected
**Then** the generated `TenantsRestController` is its only API controller and delegates only through `IEventStoreGatewayClient`
**And** the host includes authentication, controller mapping, service defaults, and gateway wiring without domain implementation, UI, state-store, pub/sub, or direct persistence dependencies.

**Given** inbound authentication is configured
**When** authority-discovery or symmetric-key modes start
**Then** issuer, audience, HTTPS metadata, dependency wiring, and a minimum 256-bit signing key are validated fail-closed
**And** unauthenticated generated routes are denied before gateway invocation.

**Given** bearer forwarding and DAPR service invocation handlers form the gateway chain
**When** an outbound request is sent
**Then** bearer forwarding remains outermost and the platform `AddEventStoreDaprServiceInvocation` handler is registered last/innermost to replace untrusted DAPR app-id and API-token headers
**And** repo-wide Tenants source guardrails reject local or append-only DAPR routing-header ownership.

**Given** AppHost and DAPR ACLs include `tenants-api`
**When** topology is inspected
**Then** the host may invoke only the required EventStore gateway command/query operations with `POST` allow actions
**And** it receives no direct Tenants domain-service or persistence component access.

**Given** unauthorized, invalid, mismatched, not-modified, command, query, cancellation, or gateway-failure cases traverse compiled generated routes
**When** runtime results are asserted
**Then** support-safe responses, exact gateway calls, token propagation, and metadata behavior match the generated contract
**And** invalid local requests produce no unintended gateway call.

**Given** the host is consumed in package mode
**When** the accepted SHA builds against EventStore Client and REST generator packages `3.82.0`
**Then** compilation completes with zero warnings and errors and focused compiled-route, handler-chain, structural, topology, and ACL lanes pass
**And** source-mode limitations caused by forbidden uninitialized nested submodules are reported without initializing them.

**Given** Story 2.5 completion is accepted
**When** external-authority evidence is reviewed
**Then** it records the admin-authorized patch, final Tenants SHA, enumerated delta, accepted host properties, and focused results
**And** the environment-blocked non-CI Tier-3 Aspire topology lane is not represented as executed evidence.

### Story 2.6: Tenants UI Client-Library Alignment and UX Evidence

As a Tenants operator,
I want the interactive UI to consume typed client libraries and display honest evidence states,
So that it remains an interactive host rather than a second external API surface.

**Requirements coverage:** Primary ownership of FR15's Tenants UI client-library and UX-evidence slice; supporting FR13, FR34, NFR14, NFR15, UX-DR20, UX-DR25–UX-DR27, UX-DR30, UX-DR38, UX-DR40, and UX-DR42.

**Architecture constraints:** AD-4, AD-14, and AD-15; this story owns presentation and host alignment, while Story 2.11 exclusively owns production provenance/lifecycle classification.

**Dependencies:** Epic 1's typed client and lifecycle contracts plus Story 2.5's external-host separation. No future Story 2.11 implementation is required for deterministic presentation fixtures.

**Historical reconciliation:** Retained as Story 2.6 and recorded as done. SHA-bound presentation baseline and Sally review are tied to Tenants `55e6000a41e7846868ff7512b79e5f7a36464a37`; the later owner-expanded fourth-pass fixes are verified but uncommitted and therefore are not substituted for that source identity.

**Acceptance Criteria:**

**Given** Tenants UI issues commands and queries
**When** its source/package dependency graphs, compiled controllers, and runtime endpoint inventory are inspected independently
**Then** it uses Tenants/EventStore typed client libraries and exposes no generated or hand-written per-message API controller or endpoint
**And** REST generator, external API host, and domain-service implementation dependencies remain absent in both modes.

**Given** a deterministic typed-client fixture supplies `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, `LocalOnly`, or `Unknown`
**When** tenant detail, list, membership, global-administrator, audit, or empty collection surfaces render
**Then** lifecycle is shown as a distinct localized, support-safe, non-colour-only indicator while threshold freshness remains separately visible
**And** the fixture is not presented as proof of real gateway provenance or persisted read-model classification.

**Given** lifecycle evidence changes while a high-impact flow is open
**When** member, configuration, metadata, tenant-lifecycle, or global-administrator mutation availability is recomputed
**Then** only projection-confirmed `Current` remains enabled and every other lifecycle fails closed immediately
**And** denial preserves the user's context and explains the evidence state without exposing transport internals.

**Given** lifecycle status changes on a page or collection surface
**When** assistive technology observes the update
**Then** the surface-level status region announces the transition once, row badges remain non-live, and focus is not moved unexpectedly
**And** empty collections still expose the snapshot lifecycle state.

**Given** English and French resources are compared
**When** canonical lifecycle, denial, loading, and support-safe messages are validated
**Then** key sets remain in parity and operational language follows the approved UX vocabulary
**And** implementation does not redefine the design system or depend on color alone.

**Given** focused UX acceptance is requested
**When** Sally and the Tenants maintainer review the evidence
**Then** the artifact records the exact Tenants SHA, accepted surfaces, test inventory, resource parity, limitations, and approval source
**And** production gateway classification evidence is cited to Story 2.11 rather than double-owned here.

**Given** Story 2.6 validation runs
**When** source- and package-mode composition, gateway-fixture, component render, mutation-gate, route guard, localization, Server, and integration fallback lanes execute
**Then** focused and full UI evidence passes under warnings-as-errors and intentionally uninitialized nested submodules remain untouched.

### Story 2.7: Pre-Authorization Registration and Provenance Correction

As an EventStore platform maintainer,
I want configured domain bindings and the live proof harness to reflect the domains actually hosted,
So that runtime selection can rely on valid handler-routing and provenance evidence without prematurely migrating a consumer.

**Requirements coverage:** Supports FR4-C2, FR4-C3 and FR4-C5 through persisted handler-route and provenance checks. Also supports FR15, NFR12 and NFR16.

**Architecture constraints:** AD-2, AD-12, AD-14, and AD-15; operational metadata remains atomic and fail-closed, and authoritative query provenance must be proved through the persisted production path.

**Dependencies:** Epic 1's query-routing and provenance contracts. This correction is independently reviewable before Story 1.20 authorization and changes no dependency identity.

**Historical reconciliation:** Retained as Story 2.7 and recorded as done. Commit `fd8ab24da230058f2f239765b68d5e0a135b4b76` removed the stale sample registrations; the correction subsequently remained an ancestor of the owner-approved Story 1.20 runtime and its complete 279/279 source integration proof. This is the current pre-authorization story, not the historical outbound-header Story 2.7 that is now Story 2.10.

**Acceptance Criteria:**

**Given** the source-topology query-provenance proof is built
**When** its AppHost is compiled and started
**Then** `UseHexalithProjectReferences=true` includes the root-declared Tenants resource and the harness waits for that real resource to become healthy
**And** no nested submodule initialization or package-mode topology substitution is required.

**Given** sample and Tenants domain-service registrations are loaded
**When** operational metadata is derived
**Then** every configured sample binding maps to an actually hosted `counter` or `greeting` domain, `admin:query-types:tenants` contains `list-tenants`, and genuine endpoint, payload, capability, or transport failures still suppress the derived index atomically
**And** absent or invalid metadata never becomes partial success.

**Given** the live persisted-path proof starts from cleared prior operational-index state
**When** the Tenants `list-tenants` route executes
**Then** the response is HTTP `200` with `HandlerComputed` provenance, no ETag or projection-version leakage, and persisted `admin:query-types:tenants` evidence confirms the handler capability
**And** the evidence cannot be satisfied by an HTTP-only assertion or mock call count.

**Given** Story 1.20 is incomplete, blocked, or non-authorizing
**When** this correction and its focused proof pass
**Then** Story 2.7 may complete without changing any Tenants, EventStore, or Builds dependency identity and existing rollback paths remain intact
**And** the correction itself does not authorize a gitlink, package, container, or deployment migration.

**Given** later compatibility work requires consumer behavior, deployment-topology, or approved-identity changes
**When** that work is identified
**Then** it is routed to Story 2.12 or another separately approved unit
**And** Story 2.7's EventStore-only scope is not silently broadened.

**Given** Story 2.7 completion evidence is reviewed
**When** the committed correction and later exact-candidate gate are traced
**Then** `fd8ab24da230058f2f239765b68d5e0a135b4b76` is present in the accepted runtime ancestry and the complete source integration lane remains green at 279/279
**And** historical references to the former outbound-header identifier remain distinguishable from this active story.

### Story 2.8: Scoped Metadata-Rich Projection Notifications

As a real-time client developer,
I want projection-changed notifications to carry bounded metadata and optional group scope,
So that clients can receive relevant freshness hints before re-querying without tenant-wide noise or payload disclosure.

**Requirements coverage:** Primary FR16; supporting NFR1, NFR6, NFR12, NFR15, and NFR16.

**Architecture constraints:** AD-8, AD-10, AD-12, AD-15, and AD-21; notifications remain at-least-once, unordered hints and never become projection-confirmed success evidence.

**Dependencies:** Existing projection notification, ETag-regeneration, SignalR authorization, and reusable client seams; it requires no later Epic 2 story.

**Historical reconciliation:** Retained as Story 2.8 and recorded as done, migrated from implementation artifact `spec-2-5-scoped-metadata-rich-projection-notifications.md`. Final reviewed revision is `c2d6faaad042a867b3bbd1e7ef74cdc491c1a487`; signal-only, scoped detail, DAPR, reusable-client, and live Redis backplane paths were verified.

**Acceptance Criteria:**

**Given** an existing signal-only projection-notification producer or consumer
**When** the additive detail path is introduced
**Then** `ProjectionChanged(projectionType, tenantId)`, `JoinGroup`, `LeaveGroup`, topic `{tenantId}.{projectionType}.projection-changed`, and group `{projectionType}:{tenantId}` remain compatible
**And** existing constructor, deconstruction, JSON-binding, and interface-implementation call sites continue to build or fail explicitly rather than silently losing detail.

**Given** a producer supplies projection type, tenant ID, optional group scope, and metadata
**When** direct or DAPR pub/sub notification transport runs
**Then** the ETag is regenerated before broadcast and a scoped detail reaches only the matching `{projectionType}:{tenantId}:{groupScope}` group
**And** a tenant-wide group does not receive scoped-only detail.

**Given** scope or metadata is null, malformed, separator-bearing, overlong, oversized, or explicitly empty
**When** producer, receiver, hub, runtime-proof, or broadcaster validation executes
**Then** aligned configured limits either reject invalid inbound data or deterministically bound producer/broadcast metadata according to the documented path
**And** empty detail intent is preserved, shared metadata is immutable, and metadata values are never logged above Debug.

**Given** a reusable SignalR client subscribes to scoped detail
**When** join, leave, callback, mismatch, reconnect, or failed-join behavior occurs
**Then** tenant authorization precedes membership changes, invalid joins consume no quota, mismatched scopes do not invoke callbacks, and reconnect rejoins the immutable scoped identity
**And** callback consumers receive isolated read-only metadata snapshots.

**Given** actor ETag regeneration or notification broadcast fails
**When** the projection-notification endpoint handles the request
**Then** actor failure returns non-success without broadcasting, while a post-regeneration broadcast failure follows the documented fail-open notification policy
**And** neither path represents the notification as command or projection completion.

**Given** focused and live validation runs
**When** contract, client, SignalR, server, validation, controller, direct/pubsub DAPR, and Redis-backplane lanes execute
**Then** scoped delivery, legacy compatibility, authorization denial, metadata bounds, cross-instance fan-out, and reconnect behavior pass under warnings-as-errors
**And** the live proof uses the packaged reusable SignalR client against the real hub/backplane path.

### Story 2.9: Generated Command-Status Location Policy

As an external API consumer,
I want a generated command's `202 Accepted` response to point to a status resource I can actually reach—or to omit the link,
So that I never poll a dangling route or use the external host as the wrong authority.

**Requirements coverage:** Historical supporting evidence for FR12-C3 and FR12-C4 covers the absolute gateway-authoritative status link and its omission when unavailable. Story 2.15 owns current identity selection. Story 2.9 also supports FR27, NFR13, UX-DR26 and UX-DR42. Story 2.2 owns generator discovery and emission.

**Architecture constraints:** AD-3, AD-4, AD-12, and AD-17; generated status locations are absolute, runtime-resolved, gateway-authoritative, and fail-closed.

**Dependencies:** Story 2.2's command-controller emission and Story 2.3's compiled external-host proof. It is independent of later FR27 command-status re-keying.

**Historical reconciliation:** Retained as Story 2.9 and recorded as done, migrated from completed Story 2.6. It closes the relative-URL defects from the Story 2.2 and 2.3 deferred ledger while leaving unrelated REST-generator hardening outside this unit.

**Acceptance Criteria:**

**Given** a host configures a valid absolute HTTP(S) gateway status base
**When** a generated command action returns `202 Accepted`
**Then** `ICommandStatusLocationBuilder` emits `{gatewayStatusBase}/api/v1/commands/status/{escapedStatusKey}` using request-time configuration
**And** the status key is read once from the single tracking field on `SubmitCommandResponse`, with no assumption that `CorrelationId` equals `MessageId`.

**Given** no valid gateway status base is configured
**When** a generated command action returns `202 Accepted`
**Then** it emits the documented `Retry-After`, preserves the response tracking key, and omits `Location`
**And** it never emits a relative `/api/v1/commands/status/...` URI.

**Given** status-base configuration is relative, uses a non-HTTP(S) scheme, contains user information, query, or fragment, or otherwise cannot form the approved authority
**When** configuration or request-time resolution occurs
**Then** public configuration rejects the invalid value support-safely and direct invalid option state fails closed without a dangling `Location`
**And** an unconfigured default builder remains resolvable for every gateway-client host.

**Given** a generated command fails at the gateway
**When** problem mapping executes
**Then** no `Location` header is emitted and the existing bounded error and retry policy is preserved
**And** status-location composition never converts failure into acceptance.

**Given** a controller contains command actions or query actions only
**When** generator source is emitted
**Then** `ICommandStatusLocationBuilder` is injected only for controllers that emit a command action, while query-only controllers keep their existing constructor surface
**And** reserved generated identifiers and warnings-as-errors prevent ambiguous or unread generated code.

**Given** the generated controller and Sample external API host are tested
**When** configured, unconfigured, failure, malformed-base, query-only, and compiled-runtime cases execute
**Then** absolute-when-configured, absent-when-unconfigured, and never-relative behavior passes across Client, generator, and Sample suites
**And** the Story 2.2 and 2.3 command-status-location deferred entries are recorded resolved without closing unrelated generator backlog.

### Story 2.10: Outbound DAPR Routing-Header Ownership

As a platform maintainer,
I want outbound DAPR service-invocation clients to replace sidecar routing headers through one platform handler,
So that caller-supplied control-plane headers cannot duplicate, hijack, or leak routing identity or API tokens.

**Requirements coverage:** Supports primary FR13 and FR14; security support for FR26 and FR28 without claiming their Epic 5 closure; supporting NFR1 and NFR14.

**Architecture constraints:** AD-3, AD-4, AD-12, and AD-18; the platform handler is the sole routing-header setter and is registered last/innermost.

**Dependencies:** Story 2.3's external-host and handler-chain proof. Tenants repository changes require their separately authorized Story 2.5/2.12 evidence boundary.

**Historical reconciliation:** Retained as Story 2.10 and recorded as done, renumbered from the completed outbound-header Story 2.7. EventStore Client, Sample API, Sample Blazor UI, and Admin UI implementation and guardrail evidence passed; later Tenants owner-approved handler migration is recorded separately and is not attributed to this EventStore-only unit.

**Acceptance Criteria:**

**Given** an outbound request already contains `dapr-app-id` or `dapr-api-token`
**When** the platform `DaprServiceInvocationHandler` runs
**Then** it removes the existing app-id header and sets exactly one configured app ID, removes any existing token header, and sets exactly one configured token only when a token is present
**And** it never leaves an injected, duplicate, or stale routing-header value.

**Given** a sidecar-routed HTTP client has bearer, authorization, or other forwarding handlers
**When** its handler chain is composed
**Then** `.AddEventStoreDaprServiceInvocation(appId, apiToken)` is appended last so the platform handler is innermost and has final control-plane authority
**And** application authorization forwarding remains otherwise unchanged.

**Given** typed gateway clients and a plain named HTTP client require DAPR service invocation
**When** Sample API, Sample Blazor UI, and Admin UI wiring is inspected
**Then** both registration shapes use the reusable Client extension with their explicit app IDs
**And** all three host-local `DaprAppIdHandler` implementations are absent.

**Given** conflicting headers or no configured API token
**When** capturing-handler tests execute
**Then** the outgoing request contains one authoritative app-id value and either one authoritative token or no token header at all
**And** assertions inspect the final outgoing header collection rather than only a clean-request happy path.

**Given** a host attempts to reintroduce local routing-header ownership or append the protected headers
**When** source and assembly guardrails run
**Then** realistic host-local `DelegatingHandler` copies and `TryAddWithoutValidation` setters fail with an AD-18 support-safe diagnostic
**And** the sole approved setter remains the platform Client handler.

**Given** the Tenants repository needs equivalent handler ownership
**When** cross-repository work is performed
**Then** it proceeds only through the Tenants maintainer-authorized external-authority boundary recorded by Story 2.5, with later runtime-identity adoption retained by Story 2.12
**And** this story neither edits Tenants silently nor claims its source/package identity.

**Given** Story 2.10 validation runs
**When** Release build, Client, Sample, Admin UI, structural-guardrail, Tier-1 CI, and local topology checks execute
**Then** configured lanes pass with warnings-as-errors and healthy host/sidecar evidence
**And** deferred theoretical guardrail generalizations remain explicitly outside this delivered invariant.

### Story 2.11: Query Provenance Consumption in Generated REST and Tenants

As an external API and Tenants UI consumer,
I want route provenance preserved and classified safely across generated REST and interactive workflows,
So that opaque validators or handler-computed responses are never presented as projection-backed lifecycle evidence.

**Requirements coverage:** Primary FR4-C6 and the FR15 Tenants query-provenance consumption slice. Supplies generated REST and Tenants consumer evidence for FR4-C3, FR4-C4 and FR4-C5. Supports FR12, FR34, NFR8, NFR14–NFR16, UX-DR20, UX-DR21, UX-DR25–UX-DR27, UX-DR38, and UX-DR40. The generated status-identity clauses remain with Story 2.15.

**Architecture constraints:** AD-3, AD-4, AD-12, AD-14, and AD-15; this is consumer-only scope and never infers lifecycle from ETag, HTTP success, payload fields, or SignalR.

**Dependencies:** Story 1.2's authoritative producer/routing contract, Story 2.2's generated REST path, and Story 2.6's Tenants presentation surface. It does not reopen those owners' scopes.

**Historical reconciliation:** Retained as Story 2.11 and recorded as done. The accepted admin-authored authority chain culminates in published Tenants merge `d2e5a1211f469041fdc593fd4e4678755f6863c8`, containing mutation-gate fix `5eed7a97b87988e2f1e286a0483490ca7ef75d2b`; later checkout `fc9a5d86436f95ace77930c0ec522fe2b3afdb45` does not replace that acceptance identity. The 2026-07-30 owner-expanded gate fixes are verified but uncommitted and are retained as such, not substituted for an approved source SHA.

**Acceptance Criteria:**

**Given** generated REST receives valid `ProjectionBacked` query metadata
**When** it emits a successful or not-modified response
**Then** it forwards only present, bounded ETag, projection version, lifecycle/freshness, served-at, warning, and paging evidence
**And** the values remain traceable through the real gateway to persisted projection state.

**Given** generated REST or Tenants receives `HandlerComputed`, `Unknown`, missing, or invalid provenance
**When** headers, retained rows, lifecycle indicators, or mutation availability are resolved
**Then** projection-backed headers are omitted, lifecycle becomes `Unknown`, and no mutation is armed
**And** ETag, HTTP success, legacy `IsStale`, payload fields, or SignalR never manufacture projection confirmation.

**Given** a not-modified response is considered for retained representation reuse
**When** its validator, provenance, or lifecycle evidence is missing or untrusted
**Then** `304` requires a strong gateway-authoritative validator permitted by route provenance, while lifecycle independently fails closed to `Unknown` unless explicitly valid on that response
**And** retained data does not inherit a prior `Current` lifecycle merely because its representation was reusable.

**Given** tenant detail, list, membership, configuration, metadata, tenant-lifecycle, global-administrator, audit, or correction surfaces consume query evidence
**When** lifecycle and provenance are transported to rows and intent gates
**Then** only projection-confirmed `Current` evidence can make a mutation eligible and all absent, invalid, or non-current combinations deny safely
**And** an available correction intent always satisfies the shared `ProjectionLifecyclePolicy.CanMutate` invariant.

**Given** a pre-conformance Tenants producer returns an incompatible audit alias or legacy projection evidence
**When** the production consumer deserializes and classifies it
**Then** the route degrades to unknown, empty, non-actionable evidence without editing the producer in this story
**And** producer correction remains with its separately authorized owner.

**Given** consumer-path validation runs
**When** generated REST runtime tests, exhaustive Tenants provenance/lifecycle matrices, component mutation guards, and the Tier-3 production-gateway persisted-path test execute
**Then** projection-backed, handler-computed, unknown, missing, invalid, `200`, `304`, retained-row, and incompatible-payload cases are covered
**And** mock-only metadata cannot close the story.

**Given** completion evidence is reviewed across repository boundaries
**When** the Tenants implementation and expanded review fixes are cited
**Then** the accepted published merge and its maintainer authority are recorded separately from later working-tree-only verification
**And** Story 2.6 UX approval cannot substitute for this provenance proof or vice versa.

### Story 2.12: Tenants Runtime Identity Adoption and Package-Mode Validation

As a Tenants release maintainer,
I want Tenants to adopt an authorized EventStore dependency graph in independently verified source and package modes,
So that consumer migration is reproducible, maintainer-approved, and honest about the exact identities each mode measures.

**Requirements coverage:** Primary ownership of FR15's Tenants runtime-identity and package-mode-validation slice; supports FR21, FR22, and FR36 without claiming Epic 3 deployed-parity closure; supporting NFR9, NFR12, and NFR16.

**Architecture constraints:** AD-2–AD-4, AD-9–AD-12, AD-14, AD-15, AD-18, and the approved Story 2.12-scoped AD-22 exception; source and package identity evidence remain distinct and no UX redesign is permitted.

**Dependencies:** Completed Story 2.7 pre-authorization correction and Story 1.20's durable activation authorization. It adopts identities only after those earlier gates and does not recreate their approvals.

**Historical reconciliation:** Retained as Story 2.12 and recorded as done under the approved 2026-07-27 re-scope. Final accepted Tenants SHA is `f9e51c66745557da4f267ab40f32294f2f27fae7`; validated source identity is EventStore `150216c3831370146814fc23d6b1437e3c97a6d5`; validated catalog identity is Builds `53d53ae42abf7c87d385a078ab260531480bbf8a` resolving EventStore packages `3.83.0`. This supersedes the prior accepted Tenants SHA `578770679b9d3bc3fdf2a8a78190f24cdad8576e`; both receipts remain required history.

**Acceptance Criteria:**

**Given** Story 1.20 lacks any durable `available` decision, consumer-migration authorization, tested runtime SHA, named EventStore/release-owner approvals, or approved package inventory
**When** Story 2.12 activation is evaluated
**Then** it remains inactive and changes no Tenants, EventStore, or Builds dependency identity
**And** prose, tags, current branch heads, or booleans outside the verified packet cannot substitute for activation authority.

**Given** activation is authorized and Tenants tracks EventStore `main` through its approved dependency automation
**When** each pristine Debug/source lane is checked before restore
**Then** the Tenants gitlink equals the checked-out EventStore `HEAD`, that SHA is reachable from canonical EventStore `origin/main`, and the evidence records the exact SHA validated
**And** both repositories are clean, no EventStore content is edited, and only Tenants-root-declared submodules are initialized.

**Given** the Tenants-pinned Builds commit supplies centralized package authority
**When** Release/package mode restores into a fresh isolated package location
**Then** exactly one published `HexalithEventStoreVersion` governs every consumed `Hexalith.EventStore*` package, all resolved assets use that version as `type: package`, and the configured public source resolves it
**And** no Tenants-local `Version`, `VersionOverride`, fallback property, or `PackageVersion` entry supplies EventStore version authority.

**Given** `Hexalith.EventStore.Gateway` and DomainService can resolve from source or packages
**When** project XML, effective conditions, and evaluated graphs are inspected in both modes
**Then** Gateway follows the same complementary source/package policy as DomainService, source mode resolves only EventStore project edges inside the validated checkout, and package mode resolves no EventStore project edge, including guarded non-output references
**And** no mixed Gateway-project/DomainService-package graph is reachable.

**Given** source and package validation must not contaminate one another
**When** the dual-mode gate runs
**Then** two separate clean clones perform their own identity check, forced restore, build, asset analysis, and mode-matched tests without shared asset files or nested submodule initialization
**And** unattended execution is bounded, warning failures remain fatal, and a green status cannot be emitted after a failed step.

**Given** Tenants `f9e51c66745557da4f267ab40f32294f2f27fae7` is evaluated
**When** final source and package dependency evidence is parsed
**Then** the source lane records 60 EventStore project edges and zero package edges against EventStore `150216c3831370146814fc23d6b1437e3c97a6d5`, while the package lane records 61 package edges, zero project edges, and only version `3.83.0` from Builds `53d53ae42abf7c87d385a078ab260531480bbf8a`
**And** the known analyzer-edge count asymmetry and non-output-reference coverage are explained rather than hidden.

**Given** high-risk compatibility cannot close on compilation or carried-forward evidence alone
**When** Contracts, Server, UI, and Integration suites execute independently in both modes at the accepted Tenants SHA
**Then** Contracts and named dependency guards pass, Server passes 738/738, UI passes 1325/1325, Integration passes 167 with one documented skip and zero failures, and both builds complete with zero warnings and errors
**And** the persisted-path Integration lane—not mock metadata or compilation—satisfies the applicable NFR16 evidence boundary.

**Given** the approved re-scope deliberately decouples source-main tracking from the published package catalog
**When** the final receipt is reviewed
**Then** it discloses that source SHA `150216c3…` is ahead of the `v3.83.0` package tree and never claims exact source/package byte parity
**And** the Release solution's incidental compilation of unconsumed EventStore source is distinguished from the verified package-only Tenants resolution graph.

**Given** cross-repository completion is claimed
**When** authority, CI, drift, and receipt evidence are checked
**Then** maintainer `jpiquot` accepts the exact published Tenants SHA, the EventStore umbrella gitlink records it, accepted CI checks are bound, and the final and prior receipts identify all carried or superseded evidence
**And** later working-tree drift, a newer dependency head, deferred guard generalizations, or an unrelated gitlink cannot silently replace the accepted identity.

### Story 2.13: Dapr Notification Distribution Qualification

As an operator,
I want notification distribution to use a qualified Dapr path wherever feasible,
So that infrastructure choice does not leak into application delivery contracts.

**Requirements coverage:** Supporting FR16, NFR5, NFR12, NFR15, NFR16 and PRD §8.4; Story 2.8 keeps FR16 contract ownership. No whole-requirement/NFR5 primary closure or readiness pass is claimed.

**Architecture constraints:** AD-1, AD-8, AD-9, AD-10, AD-12. Preserve `ProjectionChanged`, `ProjectionChangedDetail`, scoped groups, metadata bounds and projection-confirmed UI behavior.

**UX coverage:** Supporting canonical freshness/availability, reconnect/rejoin and tenant-isolation obligations; no route, wireframe or state redesign.

**Dependencies:** Delivered Story 2.8 contract/authorization baseline and existing live/profile/release gates. Coordinate the final disposition with 3.17 without making qualification and inventory cyclic prerequisites. External service access/provisioning remains separately authorized.

**Current reconciliation:** Backlog. Retain direct Redis `AddStackExchangeRedis` registration, both EventStore/Gateway package references and Gateway-linked source pending evidence. `BackplaneRedisConnectionString` / `EVENTSTORE_SIGNALR_REDIS` are unresolved runtime configuration, not accepted exceptions. See the [actionable story specification](../implementation-artifacts/2-13-dapr-notification-distribution-qualification.md).

**Acceptance Criteria:**

**Given** the current self-hosted topology and Dapr pub/sub local-hub fan-out / Azure SignalR output-binding candidates
**When** exact-profile operation/guarantee comparisons are retained
**Then** negotiation, authenticated group membership, delivery to every relevant replica, scaling, ordering, duplicates, outage, credentials and tenant authorization are supported, gap-evidenced or unresolved
**And** competing-consumer delivery to one replica or binding/component existence cannot establish equivalence.

**Given** a selected suitable Dapr design
**When** two real hosts with independent sidecars and clients on each replica exercise projection-confirmed changes, reconnect/rejoin/restart, duplicates/out-of-order delivery and outages
**Then** all relevant authorized clients retain signal/detail compatibility, scoped groups, 16-entry/2,048-byte metadata limits, opaque keys, suppression above Debug and honest freshness/availability
**And** persisted projection evidence governs success; transport acknowledgement never supplies completion.

**Given** anonymous, wrong/conflicting/malformed tenant, forged group/scope or changed/expired authorization
**When** connections negotiate, join/rejoin or receive cross-replica delivery
**Then** application authorization denies before disclosure and no tenant/group leak or downstream mutation occurs on either replica
**And** sidecar scopes or caller app IDs create no tenant grant.

**Given** neither Dapr candidate meets the required behavior
**When** reproducible exact-profile gap evidence and alternatives are reviewed
**Then** only an architecture-owner decision may accept an isolated Redis exception with evidence, owner, exact paths and review/removal trigger
**And** unknown suitability or incomplete investigation stays unresolved; no exception is approved by this proposal.

**Given** a qualified and approved replacement
**When** the runtime transition is implemented
**Then** both host graphs, linked-source registration/options, AppHost/deployment/subscription assets, credentials/scopes/health, documentation and tests change together
**And** direct Redis runtime packages/configuration retire only after compatibility and rollback proof; no silent provider fallback is added.

**Given** completion is requested
**When** the real-process/sidecar matrix, logical persisted readback, compatibility/rollback and named decision evidence pass
**Then** the packet records the proven Dapr replacement or separately accepted exact-scope exception, exact identities/commands/results and limits, and synchronizes 3.17’s disposition
**And** skipped/unknown cases remain unproven rather than qualification or conformance claims.

### Story 2.14: Canonical Tenant Boundary In Generated Controllers And The Tenants Host

As a security owner,
I want every generated controller, the Tenants API host, and the EventStore gateway's and Admin Server's tenant checks to canonicalize and validate tenants through one shared contract before routing,
So that mixed-case, missing, conflicting, or reserved tenants can never cross a tenant boundary.

**Requirements coverage:** Primary FR12-C2, OR20, NFR2's corrected tenant-boundary contract, and FR15's platform-operation and tenant-boundary slice; gate G-TENANT. Supporting: Stories 2.2, 2.4, 2.5, and 2.12, whose `done` labels remain non-authorizing for the corrected contract.

**Architecture constraints:** AD-27 (`Contracts` owns the canonicalizer and grammar), AD-10, AD-28, and AD-11 (NFR12 classification of the `system` migration).

**Dependencies:** Story 2.12; accepted Story 5.12 declaration/schema/codec delivery for the cataloged platform-operation scope, subject to its package/validation delivery gate; the owner’s scoped authorization for G-TENANT in the owning spec under AD-12. Story 5.13 owns runtime authority, exhaustive runtime parity and activation; consuming accepted declarations does not require that activation. Owner-approved migration/inventory, NFR12 compatibility and assurance prerequisites remain open, so this amendment does not automatically unblock Story 2.14. Tenants-host changes land in the Tenants repository under its owner. Boundary with Story 5.10: Story 5.10 keeps the guard against provisioning `system` as a managed tenant; this story owns request-boundary rejection, the distinct platform-operation scope, and the migration of existing `system` usage. Boundary with Story 5.2: Story 5.2 keeps Admin endpoint authorization and tenant-filter behavior; this story replaces only the tenant comparison with the shared canonicalizer (owner option 4b).

**Acceptance Criteria:**

**Given** a generated controller or a Tenants route receiving a request tenant and `eventstore:tenant` grants
**When** the boundary evaluates them
**Then** both are normalized to lowercase and checked against the AD-27 grammar through the shared `Contracts` canonicalizer
**And** missing, duplicate, conflicting-after-normalization, grammar-invalid, unauthorized, and reserved `system` inputs are rejected before routing or state access, with zero downstream work observed.

**Given** a platform-wide operation
**When** it executes
**Then** it uses a distinct, authenticated, cataloged platform-operation scope
**And** no path synthesizes or forwards `system` as a request tenant.
**And** a supplied request tenant, a mixed tenant and platform scope, or a missing declared permission is refused before downstream work.

**Given** the EventStore gateway's `ClaimsTenantValidator`, which today compares request tenants and `eventstore:tenant` grants with `StringComparison.Ordinal`, normalizes nothing, and lets a global administrator reach `system`, and Admin Server's `AdminTenantAuthorizationFilter` (`Ordinal`) and stream-query tenant filter (`OrdinalIgnoreCase`)
**When** a command, query, stream, admin-storage, SignalR hub, or Admin Server request is authorized through them
**Then** they use the same `Contracts` canonicalizer as the generated controllers and the Tenants host, so every unit accepts or rejects the same request identically
**And** no principal, including a global administrator, reaches `system` through a public tenant boundary.

**Given** the existing `system` tenant: Tenants' platform-owned aggregates and the paths that address them (such as `TenantIdentity.DefaultTenantId` and the Tenants UI command gateway), the `system` actor-ID and pub/sub topic shape in `AggregateIdentity` and `NamingConventionEngine`, and the public `RestTenantSource.System` generator option
**When** the story's migration plan is approved by the owner before implementation
**Then** each moves to the distinct platform-operation scope without editing or deleting persisted events, and persisted `system` streams and topics stay readable and attributable
**And** the plan classifies every changed public surface under NFR12: removing `RestTenantSource.System` or changing its behavior incompatibly requires an approved SemVer-major proposal, and a plan that changes AD-27 returns to `bmad-architecture` first.

**Given** compiled generated-controller tests, gateway and Admin Server tests, and Tenants runtime tests
**When** they run in the CI lane this story binds
**Then** mixed-case positives and every fail-closed negative above pass in each
**And** approval uses the G-HIGH-RISK Assurance Control at its computed level.

**Current reconciliation (2026-11-20).** The spec and tracker record Story 2.14 as in progress. The 21 November spec records the passing 5.4.0 consumer runs. The Story 2.14 owner supplies the NFR2 completion adapter. Story 9.2 integrates the G-TENANT business check and verifies the exact-subject CI seal and human attestation. Both spec and tracker completion require the applicable evidence. The October 7 proposal assigned OR20 to this story. Scope extended 2026-10-07 by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 4) to the gateway `ClaimsTenantValidator`, Admin Server's tenant checks (owner option 4b), and the migration of existing `system` usage.

### Story 2.15: MessageId-Only Command-Status Identity

As an API consumer,
I want a generated command response to link to status only with a `MessageId` valid under my endpoint's declared contract version,
So that the generator never builds a status link from a correlation identifier.

**Requirements coverage:** Primary FR12-C3, FR12-C4, and OR21; gate G-STATUS-ID. Supporting: Story 2.9, which remains `done` for the absolute-or-absent `Location` behavior while its `MessageId ?? CorrelationId` fallback is superseded.

**Architecture constraints:** AD-17 and AD-32 govern the generated status link. The November 18 decision leaves the gateway GET's bounded correlation lookup to a separate consumer-compatibility story under OR21.

**Dependencies:** Accepted Story 5.12 declaration/schema/codec delivery, subject to its package/validation delivery gate; the owner’s scoped authorization for G-STATUS-ID recorded in the owning spec under AD-12. Each contract's `Contracts` declaration is the sole source of its MessageId version, and the manifest this story validates is derived from those declarations and fails on drift. Story 5.13 owns runtime authority, exhaustive runtime parity and activation; declaration consumption does not require that activation and does not waive NFR12 compatibility, assurance or this story's other gates. No automatic unblocking follows from the 2026-10-27 amendment.

**Execution clarification (approved 2026-11-18):** The owner's `/bmad-build 2.15` request is the G-STATUS-ID authorization, recorded in `spec-2-15-messageid-only-command-status-identity.md`; deleted Story 9.1 tooling is not a prerequisite. The drift-checked `deploy/dapr/eventstore-routing-catalog.json` is the version manifest derived from the `Contracts` declarations; no second manifest is created.

**Acceptance Criteria:**

**Given** a versioned contract manifest
**When** it is validated
**Then** it assigns MessageId grammar v1 or v2 to every affected endpoint and generated contract
**And** no caller can select or override the grammar version.

**Given** an accepted command
**When** the status `Location` is computed
**Then** only a `MessageId` valid for the endpoint's version selects an absolute gateway-authoritative status URI
**And** every `MessageId ?? CorrelationId` fallback is removed from the generator, its tests, and its documentation.

**Given** compiled and runtime tests for both grammars
**When** they run in the CI lane this story binds
**Then** the accepted response keeps HTTP 202 and `Retry-After: 1`. An unusable endpoint declaration or a missing, blank or invalid-for-version `MessageId` (including noncanonical v2) omits `Location`, even if `CorrelationId` is present
**And** caller-supplied versions are ignored. A valid endpoint declaration and response identity still select the link when the caller supplies a conflicting version
**And** with a configured valid gateway status base and a version-valid `MessageId`, the link uses that `MessageId` even when `CorrelationId` differs
**And** explicit v1 compatibility is preserved, the manifest records an NFR12 compatibility classification for every changed public surface, and approval uses the G-HIGH-RISK Assurance Control at its computed level.

**Current reconciliation (2026-11-29).** Done. Owner closed Story 2.15 for the generated-REST `Location` slice ([sprint-change-proposal-2026-11-29-readiness-decisions.md](sprint-change-proposal-2026-11-29-readiness-decisions.md); custom Story 9.2 seal hold retired `2026-11-29`; 4 review passes and 11,512 Release tests passing). Story 2.20 owns retiring the gateway `GET /api/v1/commands/status/{messageId}` correlation fallback under NFR12 (`OR21`).

### Story 2.16: Bounded SignalR Detail Metadata

As an operator,
I want projection-change detail metadata bounded and never logged above Debug,
So that notification payloads stay small and support-safe.

**Requirements coverage:** Primary NFR5 and OR25, limited to the existing SignalR detail-metadata contract. Supporting: Story 2.8 (transport contract) and Story 2.13 (Dapr notification distribution).

**Architecture constraints:** None new.

**Dependencies:** The owner’s scoped authorization recorded in the owning spec under AD-12 for gate G-NFR-OWNERSHIP.

**Acceptance Criteria:**

**Given** `ProjectionChangeNotifierOptions` defaults
**When** detail metadata at exactly 16 entries and 2048 total UTF-8 bytes, and at one entry or one byte beyond, is sent
**Then** deliveries at the limit succeed and deliveries beyond it are bounded exactly as the existing contract specifies
**And** keys are treated as opaque, with no allow-listed key set.

**Given** captured framework logs above Debug level
**When** notifications carrying metadata are sent
**Then** no metadata value appears in them
**And** metadata values may appear only at Debug level or below.

**Given** the validation command this story binds
**When** it runs
**Then** it executes the tests above
**And** NFR5 is not extended to DAPR, generated APIs, or other response types.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md` as the NFR5 primary owner required by OR25.

### Story 2.17: Generated-Code And Source-Generator Build Quality

As a domain author,
I want generated controllers and the source-generator packages to build cleanly under the repository's quality rules,
So that consuming the generator never introduces warnings, nullability gaps, or identifier-parsing defects.

**Requirements coverage:** Primary NFR13 and OR26. Supporting: Stories 2.2, 2.4, and 2.9.

**Architecture constraints:** None new.

**Dependencies:** The owner’s scoped authorization recorded in the owning spec under AD-12 for gate G-NFR-OWNERSHIP.

**Acceptance Criteria:**

**Given** a representative compiled consumer of the REST source generator
**When** it builds with warnings as errors
**Then** the generated output and the generator packages build with zero warnings
**And** they conform to EventStore code style, nullable annotations, ULID identifier rules (no `Guid.TryParse` on message, correlation, aggregate, or causation identifiers), and `ConfigureAwait(false)`.

**Given** the validation command this story binds
**When** it runs in CI
**Then** a seeded violation of each rule fails it
**And** byte-stable or deterministic generator output is out of scope.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md` as the NFR13 primary owner required by OR26.

### Story 2.18: Bind Conditional Queries To The Returned Representation

As a query client, I want to reuse a cached result only when its validator identifies the selected representation.

**Requirements coverage:** Supports FR4-C3, NFR8 and NFR12. Builds on the query provenance contract in Stories 1.2 and 2.11.

#### Acceptance criteria

- Exercise the gateway with a projection returning revision 1 and no validator while the current projection advances to revision 2. The response carries the revision 1 payload, HTTP 200 and no ETag in either the header or the body. A subsequent conditional request cannot receive 304 on the strength of the later lookup.
- For an eligible projection query, a strong validator bound by the producer to the selected payload survives a 200. Repeating that query with a matching tag may yield 304 after authorization and routing. A changed representation yields 200. Preserve existing paging, provenance and freshness restrictions, including handler-computed and unknown routes.
- Replace tests that expect the post-read lookup to authenticate an untagged payload. Verify through the controller and gateway client that omitting a tag preserves the response body, independent projection metadata and legacy client behavior.

### Story 2.19: Classify And Redact Query Adapter Failures

As an API consumer, I want a stable failure code and correlation ID that support can use without exposing adapter diagnostics.

**Requirements coverage:** Supports FR4-C1 and NFR12. Covers the server adapter, gateway error handler and compatibility with existing producers.

#### Acceptance criteria

- Map supported adapter reason codes to the documented status, problem type and safe detail. Map legacy sentinels through an explicit allowlist. Treat arbitrary legacy text as an internal failure even when it contains words such as “not found”. Carry the correlation ID through both paths.
- Drive a known reason, a legacy sentinel and an unknown failure containing a synthetic marker through the ordinary handler and HTTP error pipeline. Verify the expected status and reason. Inspect both serialized ProblemDetails and captured structured log properties for the marker. Neither surface may contain the marker or the original free text.
- Run the existing paging, authorization, unsupported-query and missing-resource cases alongside the new cases. Preserve their documented status and safe diagnostic fields when the producer supplies recognized evidence.

### Story 2.20: Retire Gateway Command-Status Correlation Fallback

As an API maintainer,
I want the gateway `GET /api/v1/commands/status/{messageId}` endpoint to resolve status strictly by `MessageId` without falling back to `ICommandCorrelationIndex`,
So that command-status identity is consistent endpoint-wide under AD-17 and AD-32 with explicit NFR12 compatibility disclosure.

**Requirements coverage:** Primary OR21 gateway compatibility closure; supports FR12-C3, FR12-C4, NFR12; gate G-STATUS-ID (endpoint-wide conformance).

**Architecture constraints:** AD-17 and AD-32 (`CorrelationId` is diagnostic only and never addresses a status resource); NFR12 deprecation/breaking-change policy coordinated with Story 3.18.

**Dependencies:** Completed Story 2.15 (`done`); Story 3.18 NFR12 compatibility classification for affected clients.

**Acceptance Criteria:**

**Given** a command accepted with distinct `MessageId` and `CorrelationId`
**When** a caller requests `GET /api/v1/commands/status/{correlationId}` directly on the gateway
**Then** the gateway returns `404 Not Found` and does not fall back to `ICommandCorrelationIndex`
**And** `GET /api/v1/commands/status/{messageId}` continues to return the authorized command status record.

**Given** existing `CommandStatusController` and gateway integration tests
**When** the correlation fallback is retired
**Then** `CommandStatusController` no longer depends on `ICommandCorrelationIndex` for status resolution
**And** direct GET negative tests prove correlation-ID lookup fails closed beside a valid `MessageId` positive control
**And** affected callers, migration guidance, and the NFR12 classification (SemVer / deprecation impact) are documented in the story spec and `docs/reference/command-api.md`.

**Current reconciliation (2026-11-29):** Backlog. Added by [sprint-change-proposal-2026-11-29-readiness-decisions.md](sprint-change-proposal-2026-11-29-readiness-decisions.md) per owner decision on PRD §12 `OR21`.

## Epic 3: Maintainers Can Release Reproducible, Verifiable Artifacts

Maintainers can build, test, package, publish, and verify EventStore independently of local checkout state, reject invalid candidates without granting authority, and prove exact package and deployed-runtime lineage for a conforming release.

### Story 3.1: Re-Tier Live-Sidecar Tests from the Release Gate

As a release maintainer,
I want deterministic and live-DAPR tests physically separated into independently executed lanes,
So that live infrastructure coverage remains visible without becoming a semantic-release dependency.

**Requirements coverage:** Primary FR17 and NFR10; supporting NFR16.

**Architecture constraints:** AD-11 and AD-12; test-project ownership, unfiltered commands, and persisted live evidence define the lane boundary.

**Dependencies:** None. Story 3.10 is a local preflight companion, not a prerequisite; later Integration-CI recovery and broad classification remain Epic 7 responsibilities.

**Historical reconciliation:** Retained as Story 3.1 and recorded as done after the approved dedicated-project correction. Final candidate evidence used FrontComposer `b6efcad5` and Tenants `7d7b7012`; PR #334 merged the closure as `7ab1f08d`. The nonconforming squash subject and ruleset bypass remain historical governance evidence, not a reason to manufacture a release-neutral success claim.

**Acceptance Criteria:**

**Given** a test requires a live DAPR sidecar or production-equivalent live topology
**When** project ownership and traits are enumerated
**Then** it resides under `tests/Hexalith.EventStore.Server.LiveSidecar.Tests`, carries `Category=LiveSidecar`, and binds to its applicable live collection such as `DaprTestContainer` or `Oq8Postgresql`
**And** `Server.Tests` contains neither a live-sidecar trait nor the live DAPR fixture, while deterministic mocked/sentinel tests remain there.

**Given** blocking CI and release gating are inspected
**When** shared workflow inputs and same-head verification run
**Then** `Server.Tests` executes unfiltered without DAPR and `Server.LiveSidecar.Tests` is absent from the blocking project input
**And** release requires a successful deterministic CI result for the exact live `main` SHA without depending on Integration Tests.

**Given** the dedicated Integration Tests workflow runs
**When** its live-sidecar job executes
**Then** it initializes DAPR, runs `Server.LiveSidecar.Tests` unfiltered, and uploads TRX and coverage evidence even on test failure
**And** its triggers and concurrency remain independent of semantic-release publication.

**Given** the Redis/DAPR or OQ8 PostgreSQL fixture initializes
**When** live assertions begin
**Then** required Redis or PostgreSQL, placement, scheduler, health, and bounded warm-up prerequisites are established for the applicable topology
**And** state-dependent behavior is verified through fixture/read-back evidence rather than HTTP status or mock calls alone.

**Given** a control plane, container runtime, placement ring, or required app port is unavailable or contaminated
**When** a live test fails before trustworthy product evidence exists
**Then** the result is recorded support-safely as an environment blocker, including failed attempts, rather than averaged away or called a product pass
**And** no threshold, fixture, or lane boundary is weakened without a separately proven defect.

**Given** Story 3.1 validation runs against one candidate workspace
**When** Release build and both unfiltered projects execute
**Then** the build completes with zero warnings/errors, deterministic `Server.Tests` records 2,867 passed and 25 documented skips, and live-sidecar validation records the 49-test result plus any preceding environment-blocked attempt
**And** no trait filter is used to manufacture separation.

**Given** lane documentation and authority sources are reconciled
**When** completion evidence is reviewed
**Then** repository workflows, shared callers, solution/project files, `docs/ci.md`, exact dependency inputs, and the current 17-class/two-collection inventory are cited without turning counts into permanent invariants
**And** repository-specific rules are not copied into synchronized universal assistant instructions.

### Story 3.2: Harden DAPR ETag Timeout for Integration Conditions

As a test maintainer,
I want the DAPR ETag actor timeout to be overridable per service instance while preserving its production default,
So that cold-start integration latency does not masquerade as fail-open ETag behavior.

**Requirements coverage:** Primary FR18; supporting NFR16.

**Architecture constraints:** AD-12; deterministic tests prove timeout mapping and independence, while live evidence proves the persisted actor-state outcome.

**Dependencies:** Story 3.1's physical deterministic/live lane separation.

**Historical reconciliation:** Retained as Story 3.2 and recorded as done. The production seam originally shipped in PR #271 at commit `13320952`; this story closed the missing deterministic override guard without changing production behavior. Owner-ratified dependency advances and direct-to-main/process irregularities remain recorded history, not part of the FR18 runtime unit.

**Acceptance Criteria:**

**Given** normal DI constructs `DaprETagService` without a custom timeout
**When** it creates an ETag actor proxy
**Then** the per-instance `ActorProxyOptions.RequestTimeout` is three seconds and existing scoped `IETagService` registration remains compatible
**And** no unrelated `TimeSpan` or options registration changes the default.

**Given** a caller supplies an explicit timeout
**When** `GetCurrentETagAsync` creates its actor proxy
**Then** the exact supplied value is captured at call time in the `ActorProxyOptions` passed to `CreateActorProxy`
**And** two services constructed before either invocation retain independent timeout values rather than sharing mutable static options.

**Given** the live ETag test needs cold actor-activation tolerance
**When** it constructs the service with a 30-second override and regenerates an ETag
**Then** the service returns the exact Redis-persisted self-routing ETag instead of fail-open `null`
**And** the persisted value retains the `{base64url(projectionType)}.{opaque-id}` contract.

**Given** a genuine actor-edge failure or cancellation occurs
**When** ETag retrieval executes
**Then** non-cancellation actor failures preserve the documented logged fail-open `null`, while `OperationCanceledException` remains distinguishable and is rethrown
**And** argument and actor-identity validation remain unchanged.

**Given** the deterministic override tests are mutation-checked
**When** production options are temporarily made shared/static or the override is ignored
**Then** the call-time capture or per-instance-independence fact fails, and both pass again after restoring the production source byte-for-byte
**And** no live sidecar is required to detect either mapping regression.

**Given** Story 3.2 validation runs in Release/package mode
**When** focused, full deterministic, and live suites execute
**Then** `DaprETagServiceTests` passes 16/16, unfiltered `Server.Tests` passes 2,869 with 25 documented skips, the ETag live class passes 2/2, and the full live project passes 49/49 with zero failures
**And** builds complete with zero warnings/errors and persisted ETag evidence is cited by value rather than inferred from test status.

**Given** the FR18 boundary is reviewed
**When** completion is accepted
**Then** the three-second production default, per-instance options, fail-open/rethrow contract, 30-second live value, fixture thresholds, and CI lane wiring remain unchanged
**And** optional appsettings/`IOptions` runtime tuning and unrelated integration hardening remain deferred.

### Story 3.3: References-Based Submodule Layout

As a repository maintainer,
I want root-declared Hexalith modules, build paths, documentation, and Aspire metadata to use the `references/` convention,
So that external checkouts remain separated from EventStore source without fragile root-level path assumptions.

**Requirements coverage:** Primary FR19; supporting NFR9.

**Architecture constraints:** AD-9, AD-11, and AD-12; only root-declared submodules are in scope, `.slnx` remains authoritative, and the flexible resolver is preserved.

**Dependencies:** None. Story 3.5 consumes this verified layout but is not required to complete it.

**Historical reconciliation:** Retained as Story 3.3 and recorded as done. The layout shipped through the approved 2026-06-26 correction and was reverified at `1d42528b`; the later source-inspection hardening added `*.cs text eol=lf` and brought AppHost validation to 54/54. Concurrent Memories/Tenants gitlink bundling was retroactively accepted as an exception and is not represented as the layout implementation.

**Acceptance Criteria:**

**Given** the repository root `.gitmodules` is inspected
**When** every root-declared path is enumerated
**Then** all seven Hexalith submodules are declared beneath `references/` and no root-level `Hexalith.*` directory is required
**And** no nested submodule is initialized, updated, or treated as a root dependency.

**Given** package or explicit source mode evaluates repository paths
**When** `Directory.Build.props`, `Directory.Packages.props`, and `Hexalith.EventStore.slnx` are processed
**Then** local/default Builds, Tenants, Commons, and other module paths resolve through `references/`
**And** the 46-project `.slnx` restores and builds in Release/package mode without creating or using a legacy `.sln`.

**Given** assistant instructions, documentation, workflows, generated references, and root-owned source mention Hexalith checkouts
**When** stale-path scans run
**Then** actionable paths use `references/Hexalith.*`, while historical proposal examples, namespace/type names, submodule-owned content, and tree children visibly nested beneath `references/` are classified rather than rewritten
**And** the synchronized instruction entry points continue to locate the baseline without embedding EventStore-specific policy.

**Given** a consuming AppHost resolves EventStore project metadata
**When** `RepositoryProjectPaths` and `EventStorePlatformProjectMetadata` execute
**Then** the flexible helper supports the current repository, dependency checkout, parent layout, and `references/<module>/...` fallback cases
**And** it is not replaced by a fixed references-only path that would break valid hosting contexts.

**Given** tracked C# source may be checked out on different platforms
**When** AppHost source-inspection guards parse structural blocks
**Then** repository attributes enforce LF for `*.cs`, readers normalize CRLF narrowly where needed, and equivalent LF/CRLF fixtures produce the same result
**And** whole-file guards still reject infrastructure references outside an extracted local block.

**Given** Story 3.3 validation runs
**When** layout scans, `.slnx` listing, restore, Release build, resolver tests, AppHost tests, and Tier-1 regression execute
**Then** root layout and path facts pass, build has zero warnings/errors, AppHost passes 54/54, and no stale root-owned path remains
**And** exact command results distinguish project counts from output-line counts.

**Given** unrelated gitlink or submodule content changes are present
**When** story scope and completion evidence are reviewed
**Then** they are preserved and excluded unless separately authorized, reachable, and explicitly recorded
**And** this verification does not rerun the migration, redesign dependency modes, or absorb shared-workflow work.

### Story 3.4: Aspire Security Resource Naming

As an operator,
I want the Keycloak-backed Aspire resource to use the service-role identity `security`,
So that topology, diagnostics, generated deployment output, and guidance expose a stable role rather than an implementation name.

**Requirements coverage:** Primary FR20; supporting NFR9 and NFR16.

**Architecture constraints:** AD-9 and AD-12; resource identity changes are topology-wide, while Keycloak implementation/configuration terminology remains intact.

**Dependencies:** Story 3.3's verified AppHost/project layout. Source-mode Tenants topology coverage is a separately recorded CI follow-up, not a completion dependency.

**Historical reconciliation:** Retained as Story 3.4 and recorded as done at final revision `1f59b3f09fe7137c849fd52516e727f7c70a297b`. The production default already existed; this verification/reconciliation added literal app-model guards, operator-document corrections, generated Compose proof, and live topology evidence without changing production source.

**Acceptance Criteria:**

**Given** default EventStore security options with Keycloak enabled
**When** the reusable helper and actual AppHost model are built
**Then** the Keycloak-backed resource is named by the literal `security`, matching `DefaultResourceName`, while the supported override remains available
**And** realm import, authentication wiring, endpoint behavior, preferred-port walk-forward, and Keycloak-specific implementation names remain unchanged.

**Given** an application uses `WithSecurityDependency`
**When** its model annotations are inspected
**Then** reference and wait relationships target the `security` resource with their documented exact cardinalities and no relationship targets `keycloak`
**And** the expected dependents are EventStore, Admin Server, Admin UI, Sample API, Sample UI, plus Tenants resources only when those resources exist in the compiled topology.

**Given** integration fixtures, UI authority fixtures, operator documentation, agent guidance, and deployment examples refer to the identity provider
**When** Git-tracked text is audited
**Then** resource, service, DNS, endpoint-client, wait, and Compose identities use `security`
**And** Keycloak remains the correct word for images, implementation APIs, realms, token flows, options, and configuration keys.

**Given** the stale-role audit runs
**When** its positive controls and audited path coverage are mutation-tested
**Then** every intended tracked tree and root Markdown contributes input, seeded obsolete identities fail the guard, and generated/build output is excluded
**And** a missing path, Git error, or vacuous scan cannot be reported as clean.

**Given** Docker Compose output is generated into a validated temporary directory
**When** the artifact is inspected before bounded cleanup
**Then** it contains one `security` service, exactly five applicable dependents, internal `security:8080` DNS, `OTEL_SERVICE_NAME=security`, and no `keycloak` service or DNS identity
**And** documentation distinguishes the preferred host `:8180` from container target `:8080` and does not prescribe unsafe broad deletion.

**Given** the live AppHost is run with security enabled
**When** `aspire wait` and filtered `aspire describe` evidence are captured without printing secrets
**Then** `security` is a healthy running container with `OTEL_SERVICE_NAME=security`, the five application resources wait on it, and no display name is `keycloak`
**And** lifecycle or CLI-environment failures are reported separately rather than weakening the identity contract.

**Given** Story 3.4 validation runs
**When** package-mode restore/build, focused helper/model/port tests, full AppHost tests, Admin UI authority fixtures, JSON validation, audit, Compose publish, and live proof execute
**Then** Release build has zero warnings/errors, focused classes pass 8/8, 3/3, and 20/20, full AppHost passes 63/63, Admin UI classes pass 9/9 and 7/7, and generated/live identity checks pass
**And** deferred CLI-flag, shared-temp, source-mode-CI, and version-documentation issues remain explicit and do not become hidden acceptance claims.

### Story 3.5: Shared Package Catalog and Source/Package Reference Modes

As a package maintainer,
I want dependency mode selected explicitly and every source-owned NuGet version governed by Hexalith.Builds,
So that source debugging is intentional, package builds are reproducible, and consumers cannot mask shared updates.

**Requirements coverage:** Primary FR21; supporting NFR9 and NFR16.

**Architecture constraints:** AD-11 and AD-12; package mode is the universal default, source is explicit opt-in, and every owning repository retains its own approval boundary.

**Dependencies:** Completed Story 3.3 references layout plus completed Stories 1.20 and 2.12 for the reconciled Tenants Gateway graph.

**Historical reconciliation:** Retained as Story 3.5 and recorded as done. The closed seven-repository inventory is Builds, EventStore, Commons, FrontComposer, Memories, PolymorphicSerializations, and Tenants. Final read-only validation bound EventStore `e4618d9114c8824fd50fdfc8d135438aa261377c` and Builds `61e43b18b59176e33ef8d389028900292905fbad`; a later-discovered repository requires a named follow-up rather than reopening this frozen inventory.

**Acceptance Criteria:**

**Given** `UseHexalithProjectReferences=true` is explicitly supplied
**When** an external Hexalith dependency is evaluated
**Then** available root-declared source is selected, while missing source activates the centrally pinned package fallback
**And** explicit `UseHexalithProjectReferences` wins over contradictory legacy `UseNuGetDeps` input.

**Given** `UseHexalithProjectReferences` is unset or explicitly `false`
**When** Debug, Release, or configuration-less evaluation runs
**Then** package references are selected and no external source edge activates
**And** every conditional dependency resolves through exactly one active source/package edge in each mode.

**Given** a project is a same-repository component or a non-packaged application host
**When** dependency pairs are normalized
**Then** same-repository references remain project references and AppHost/Admin application edges remain genuine source-only host relationships
**And** no fake package identity is invented merely to make modes appear symmetrical.

**Given** a build changes dependency mode
**When** restore, build, or test validation runs
**Then** the selected mode performs a fresh restore before any `--no-restore` operation and shared workflows pass explicit Release/package intent
**And** stale project-reference assets cannot contaminate package evidence.

**Given** the seven inventoried repositories and shared Builds governance surfaces are scanned
**When** package-version authority is evaluated
**Then** every source-owned dependency version originates in the Builds catalog and consuming props/projects contain no local `PackageVersion`, `VersionOverride`, fallback version property, or versioned package reference
**And** each repository's exact owner, scope, commit, rollback, and validation evidence is retained.

**Given** EventStore's former local masks and packable ServiceDefaults edge are reconciled
**When** effective catalog and packed metadata are inspected
**Then** Builds supplies exactly one `NBomber.Http` `6.2.1` and `xunit.v3.extensibility.core` `3.2.2` row, the unused Commons.ServiceDefaults source edge is absent, and EventStore package metadata contains no unintended Commons.ServiceDefaults dependency
**And** migrated identities resolve exactly once.

**Given** current catalog versions are adopted
**When** behavioral consumers execute
**Then** `System.CommandLine` `2.0.10`, `ModelContextProtocol` `1.4.1`, `Microsoft.Extensions.TimeProvider.Testing` `10.8.0`, NBomber `6.5.0`, and Playwright `1.61.0` are inherited and exercised
**And** the migration cannot pass as a formatting-only edit.

**Given** Tenants consumes EventStore Gateway and DomainService
**When** source and package graphs are evaluated after authorized Story 2.12 alignment
**Then** both dependencies follow complementary mode conditions and package mode contains no mixed Gateway-project/EventStore-package graph
**And** no Tenants dependency identity is changed by this story itself.

**Given** documentation, scripts, samples, and dependency automation are reviewed
**When** catalog ownership is communicated and checked
**Then** Builds is named as the sole version owner, `scripts/check-doc-versions.sh` reads the shared catalog, official samples do not invite local versions, and consumer NuGet Dependabot updates are disabled
**And** tool manifests, SDK pins, ephemeral fixtures, and caches are explicitly classified as non-CPM rather than rewritten.

**Given** Story 3.5 validation runs across the closed inventory
**When** catalog validators, mode truth tables, ownership scans, fresh source/package builds, packed metadata, focused consumer suites, and full Debug/source integration execute
**Then** Builds validates 284 entries, EventStore Contracts passes 817/817, both EventStore solution modes build with zero warnings/errors, all inventoried consumer projects validate, and Integration passes 279/279 with native lease cleanup
**And** no nested submodule, unrelated version refresh, release-manifest change, publication, or gitlink mutation is smuggled into closure.

### Story 3.6: Manifest-Driven Release Packaging

As a release maintainer,
I want one fail-closed manifest and package-metadata contract to govern EventStore packing and validation,
So that release output cannot omit, rename, disguise, or accidentally include packages outside the approved inventory.

**Requirements coverage:** Primary FR22; supporting NFR9, NFR11, and NFR16.

**Architecture constraints:** AD-11 and AD-12; `tools/release-packages.json` is the sole package inventory and validation inspects archive bytes/metadata rather than filenames alone.

**Dependencies:** Story 3.5's package-safe dependency modes and shared catalog authority.

**Historical reconciliation:** Retained as Story 3.6 and recorded as done at final revision `13ccd4fdf6f3b9cc5f85c6747ca62566dd45204f`. The accepted inventory contains exactly 14 root-owned EventStore packages; the unscoped GitHub Release asset glob remains a documented follow-up mitigated by fail-closed prepare validation, not a second inventory authority.

**Acceptance Criteria:**

**Given** `tools/release-packages.json` is loaded
**When** its entries and evaluated projects are normalized
**Then** exactly 14 unique `Hexalith.EventStore*` package IDs map to existing, packable projects contained beneath root `src/`, with evaluated `PackageId` equality
**And** malformed, duplicate, missing, out-of-scope, submodule, mismatched, or omitted packable-project cases fail before packing.

**Given** a valid release inventory and semantic version
**When** pack commands are generated
**Then** exactly the 14 manifest projects are packed in manifest order with Release, `GeneratePackageOnBuild=false`, and `UseHexalithProjectReferences=false`
**And** dependent builds and non-manifest `src/` projects cannot emit additional packages.

**Given** release archives are produced
**When** semantic-release and CI validators inspect them
**Then** canonical filenames, embedded NuGet IDs, versions, package types, dependency groups, and archive paths match the manifest contract
**And** missing, extra, duplicate, renamed, foreign, mixed-version, noncanonical-case, forged-tool-type, or malformed archives fail closed.

**Given** a package contains internal or external Hexalith dependencies
**When** every applicable target-framework group is validated
**Then** complete unique dependency identities use the exact release/catalog versions and no source project/path resolution leaks into metadata or archive entries
**And** Gateway independently retains its required Admin.Abstractions, Server, Contracts, and ServiceDefaults package edges.

**Given** archive metadata or entries contain traversal, rooted, drive-relative, UNC, home-relative, `bin/`, `obj/`, `artifacts/`, project-file, or checkout-path shapes
**When** the whole namespaced nuspec and archive are scanned
**Then** validation rejects the archive with a bounded diagnostic naming the matched evidence
**And** XML encoding, attribute/element position, sibling sections, or path separator choice cannot bypass the check.

**Given** each manifest package is tested as a consumer
**When** isolated package-only fixtures restore and build
**Then** each of the 13 library packages resolves only from the local release directory plus approved public dependencies, and the one manifest-owned tool package installs from its isolated package cache
**And** direct sibling references or source checkout state cannot mask missing metadata.

**Given** semantic-release commands are governed
**When** prepare and publish ordering is inspected
**Then** pack precedes both archive-aware validators, credentials are checked before irreversible publish, and NuGet push is scoped exactly to `./nupkgs/Hexalith.EventStore.*.nupkg`
**And** validation timeouts and the whole-inventory deadline prevent a hung project evaluation from becoming an indefinite release.

**Given** Story 3.6 validation runs
**When** dry pack, Contracts build/tests, real 14-package pack, both validators, isolated consumers, mutation cases, and whitespace checks execute
**Then** 14 safe commands are produced, focused manifest tests pass 89/89, full Contracts passes 878/878, all archives validate, and all 14 isolated consumers succeed
**And** no package, registry, GitHub Release, submodule, or external publication mutation is performed by this story.

### Story 3.7: Shared Workflow Caller Migration

As a repository maintainer,
I want EventStore CI, release, and security workflows to delegate to approved Hexalith.Builds workflows,
So that module-specific automation stays thin while deterministic and live-infrastructure lanes retain distinct release semantics.

**Requirements coverage:** Primary FR25 and NFR10; supports FR17 and FR22.

**Architecture constraints:** AD-11 and AD-12; shared callers own reusable execution while repository files retain only module-specific triggers, permissions, secrets, concurrency, and inputs.

**Dependencies:** Story 3.1's physical test split and Story 3.6's manifest-backed package entry points.

**Historical reconciliation:** Retained as Story 3.7 and recorded as done, split from the completed combined `spec-3-7-shared-ci-cd-security-gates-and-supply-chain-backlog.md`. This story owns caller migration only; reference/cache/publish safety remains Story 3.8 and unresolved publishing capabilities remain Story 3.9.

**Acceptance Criteria:**

**Given** CI, release, CodeQL, dependency-review, and commitlint workflow files are inspected
**When** migration is complete
**Then** each is a thin caller of its approved Hexalith.Builds reusable workflow at the governed reference
**And** local YAML contains only EventStore triggers, concurrency, permissions, secrets, timeouts, and documented input values.

**Given** deterministic test inputs are passed to shared domain CI
**When** its test lane runs
**Then** `Server.Tests` executes unfiltered and no DAPR installation, `Category!=LiveSidecar` filter, or live project is required for the blocking lane
**And** every deterministic test project is classified into an executable shared-CI input.

**Given** live-sidecar coverage exists
**When** the dedicated Integration Tests workflow executes
**Then** it initializes DAPR and runs the physical `Server.LiveSidecar.Tests` project unfiltered with visible result artifacts
**And** release has no dependency on this advisory infrastructure lane.

**Given** browser, governance, or evidence suites are intentionally non-release-blocking
**When** advisory workflow inputs execute
**Then** required Playwright browser prerequisites are installed, outcomes remain visible, and every included or deferred project has explicit lane ownership
**And** advisory classification cannot be satisfied by an incidental documentation mention.

**Given** shared domain CI invokes EventStore package validation
**When** it calls repository `scripts/` compatibility entry points
**Then** those wrappers delegate to the manifest-governed pack, archive validation, and package-only consumer contracts
**And** CI's synthetic version is normalized consistently without suppressing downgrade failures.

**Given** shared domain release prepares artifacts
**When** the EventStore caller supplies its publication inputs
**Then** semantic-release remains responsible for the 14 manifest packages and the only container mapping is `src/Hexalith.EventStore/Hexalith.EventStore.csproj|eventstore`
**And** no Sample, Admin, or additional container is introduced by caller migration.

**Given** a push reaches `main`
**When** commit and release governance runs
**Then** direct pushes are covered by commitlint and release verifies that the successful deterministic CI result belongs to the exact source head before continuing
**And** shared-caller delegation does not weaken branch or release semantics.

**Given** Story 3.7 validation runs
**When** workflow scans, wrapper compilation, package dry-run/validation, lane inventory, deterministic tests, live-project listing, Release build, and documentation checks execute
**Then** thin callers, 14-package scope, independent lanes, and `.slnx`-only operation pass with warnings-as-errors
**And** no shared Builds workflow, nested submodule, publication target, or external artifact is modified without separate authority.

### Story 3.8: Workflow Reference and Validation Safety

As a release maintainer,
I want workflow references, caches, source identity, credentials, package validators, and publish ordering to fail safely,
So that shared automation cannot reuse an incompatible graph or begin an irreversible release from untrusted inputs.

**Requirements coverage:** Supports primary FR22 and FR25; primary NFR9 and NFR11; supporting NFR10 and NFR16.

**Architecture constraints:** AD-11 and AD-12; reusable-workflow authority, manifest identity, exact source, and pre-publication checks are independently guarded.

**Dependencies:** Stories 3.6 and 3.7.

**Historical reconciliation:** Retained as Story 3.8 and recorded as done, split from the completed combined Story 3.7 specification and subsequent hardening. Shared development callers generally use their governed `@main` contract; the production release caller and `builds-execution-sha` are locked together at exact Builds commit `f75daebd4c522c081a6f62e274cf25e07971de69`.

**Acceptance Criteria:**

**Given** shared workflow and action references are scanned
**When** caller authority is evaluated
**Then** each reference uses its approved moving or immutable policy, and the production release caller's workflow revision exactly equals its `builds-execution-sha`
**And** a stale, mismatched, unapproved, or locally reimplemented reference fails governance.

**Given** source and package dependency modes can produce incompatible assets
**When** workflows restore or reuse caches
**Then** each mixed-mode cache key includes the relevant dependency-mode and catalog inputs, while fixed package-only lanes cannot restore source-mode build outputs
**And** a mode switch performs a fresh restore before `--no-restore` build or test.

**Given** release is manually dispatched
**When** the unprotected `verify-source` preflight runs
**Then** the dispatch ref is `refs/heads/main`, its source is a lowercase 40-hex SHA equal to the live main tip, and a successful completed push-CI run exists for that exact SHA
**And** the protected production release job cannot start on stale, branch, PR, or merely similar CI evidence.

**Given** release credentials and destinations are required
**When** semantic-release verifies or publishes
**Then** NuGet, container-publisher, and registry credentials plus destination/tag/source invariants are checked before Git-tag creation or any NuGet/container write, and the destination is rechecked immediately before publish
**And** absent, blank, malformed, or mismatched secret/identity evidence fails before irreversible mutation.

**Given** package and container scope are declared
**When** caller inputs and semantic-release commands are validated
**Then** the package manifest path and independent expected count remain `tools/release-packages.json` and 14, NuGet push uses only the EventStore-scoped glob, and only the `eventstore` container mapping is enabled
**And** prefix-collision IDs, missing/extra archives, or alternate manifest scope cannot redefine the gate.

**Given** release prepare and publish commands are inspected
**When** ordering assertions execute
**Then** packing precedes archive validation, all validation precedes publication, NuGet secrets are proven before NuGet push, and container publication uses the helper installed by the same governed shared publisher
**And** a partially prepared artifact set cannot be called a release success.

**Given** deterministic, advisory, and live lanes are classified
**When** guardrails scan projects and workflow inputs
**Then** live-sidecar tests remain outside release, advisory Playwright installs Chromium, evidence uploads occur on failure, and all projects have an executable or explicitly deferred owner
**And** timeouts are sufficient for the declared workload without becoming unbounded.

**Given** Story 3.8 validation runs
**When** YAML/reference scans, cache assertions, exact-source and secret-preflight mutation fixtures, manifest/package wrappers, release-order tests, Release build, and `docs/ci.md` consistency checks execute
**Then** every unsafe reference, source, cache, credential, package scope, or ordering mutation fails with a support-safe diagnostic and the accepted path remains green
**And** validation does not itself publish, tag, deploy, or modify registry state.

### Story 3.9: Supply-Chain Publishing Backlog

As a release owner,
I want unresolved supply-chain publishing work captured as a reviewed backlog product,
So that credential modernization and artifact provenance gaps remain visible without being silently implemented or conflated with completed safeguards.

**Requirements coverage:** Supports primary FR25 and NFR11.

**Architecture constraints:** AD-11 and AD-12; this is a planning/evidence artifact only and grants no workflow, credential, registry, repository-setting, or runtime authority.

**Dependencies:** Completed Stories 3.6–3.8. No later release story is a prerequisite; later evidence may be cited without retroactively authorizing this backlog.

**Historical reconciliation:** Retained as Story 3.9 and recorded as done. The accepted product `_bmad-output/planning-artifacts/backlog/supply-chain-publishing.md` contains seven open items and a five-theme crosswalk; Administrator was explicitly delegated Paige's artifact-owner and Amelia's feasibility-review roles on 2026-08-01.

**Acceptance Criteria:**

**Given** current release callers, semantic-release commands, credential guidance, package validators, security callers, and release evidence are inspected
**When** unresolved supply-chain work is cataloged
**Then** the standalone backlog contains exactly the evidenced open inventory rather than hiding items in a completed implementation story
**And** every cited repository-relative evidence path exists and records its verification date.

**Given** trusted publishing, attestations, SBOMs, provenance, and credential modernization are required themes
**When** theme completeness is reviewed
**Then** each theme maps to at least one open item or an explicit evidence-backed no-gap disposition
**And** the accepted crosswalk maps trusted publishing to SCP-1, attestations to SCP-4/SCP-5, SBOM to SCP-3, provenance to SCP-3–SCP-7, and credential modernization to SCP-1/SCP-2.

**Given** a backlog item is recorded
**When** its schema is validated
**Then** it states lifecycle, scope, accountable owner roles, dependencies, risks, minimum validation expectations, and current evidence paths
**And** naming an external owner records coordination need without claiming that owner has accepted delivery.

**Given** lifecycle classifications are used
**When** an item's status is reviewed
**Then** `open`, `blocked`, `accepted-risk`, and `closed` retain their documented distinct meanings and review requirements
**And** no open gap is represented as implemented merely because its feasibility was reviewed.

**Given** manifest, archive/consumer, exact-source/publisher, credential/destination, and OCI mapping controls are already complete
**When** the backlog baseline is assembled
**Then** each closed safeguard is listed with its current evidence paths and remains closed
**And** changing or reopening one requires a new approved implementation story.

**Given** focused read-only validation runs
**When** credential/theme, shared-reference, publication-capability, and evidence-path scans execute
**Then** current API-key/Zot use and all seven unresolved items are evidenced, the release caller's immutable pin and other callers' current policy are classified, and no hidden trusted publishing, SBOM, attestation, or signing capability is found
**And** validation performs no external publication or settings mutation.

**Given** Paige and Amelia review is required
**When** Administrator acts under the recorded explicit delegation
**Then** the seven-item inventory, feasibility boundary, evidence paths, and closed-control baseline receive a dated accepted disposition
**And** delegation does not accept implementation ownership for external maintainers.

**Given** Story 3.9 is complete
**When** any future team reads the artifact
**Then** it can select a separately approved, owner-coordinated implementation story with defined risks and validation expectations
**And** this planning story itself authorizes no publishing, workflow, credential, registry, package, container, repository, or runtime change.

### Story 3.10: Generated API DAPR/Aspire Smoke Preflight

As a developer validating generated API behavior,
I want a support-safe local preflight for environment, topology, sidecars, endpoints, and persisted state,
So that infrastructure blockers are distinguished from product defects before runtime evidence is accepted.

**Requirements coverage:** Validation support for FR17 and FR34; primary NFR16; supporting NFR1, NFR2, and NFR15.

**Architecture constraints:** AD-9 and AD-12; the tool is read-only by default, topology mutation requires an explicit flag, and HTTP status alone is never full evidence.

**Dependencies:** Story 3.1's live-lane boundary and Epic 2's generated Sample API surface.

**Historical reconciliation:** Retained as Story 3.10 and recorded as done, reissued from historical Story 3.8. The completed tool, commands, live results, and review record remain in the superseded artifact; the active identity strengthens future success evidence to require both persisted event and persisted read-model/query-state read-back without reopening the tooling implementation.

**Acceptance Criteria:**

**Given** the preflight runs with no start flags
**When** it checks a developer environment
**Then** it performs read-only Docker, Aspire CLI, DAPR CLI/runtime, `daprd`, placement, scheduler, topology, and endpoint probes without starting processes or containers
**And** any mode that starts control-plane or Aspire resources requires an explicit flag and reports the exact bounded command.

**Given** a required prerequisite is missing, unhealthy, disconnected, denied, or unreachable
**When** classification executes
**Then** it emits a support-safe `blocked-environment` result and minimal documented next action before product smoke begins
**And** a later timeout, HTTP failure, or higher numeric exit code cannot overwrite that root classification.

**Given** a live Aspire topology exists
**When** `aspire describe` output is parsed
**Then** EventStore, Sample domain, generated Sample API, Redis/statestore, and their DAPR sidecars are discovered by display name and published endpoints, with optional Tenants reported only when present
**And** local HTTP is preferred, an HTTPS-only or endpoint-less required host follows the documented fail-closed policy, and private addresses are not disclosed.

**Given** EventStore or generated-API sidecar metadata is available
**When** diagnostics inspect it
**Then** app ID, local DAPR endpoint/port, metadata availability, actor `hostReady`, placement connectivity, scheduler state, health, and access denial are classified distinctly
**And** DAPR API tokens, bearer tokens, JWTs, connection strings, raw metadata, payloads, or stack traces are never printed.

**Given** `--sample-api-smoke` is explicitly requested in approved local dev-auth mode
**When** the generated command and query routes execute
**Then** the command returns `202` with its valid `Location`/`Retry-After` contract, the query returns `200` with ETag, and revalidation returns `304`
**And** unreachable/auth/control-plane failures remain environment classifications while a healthy missing/broken generated route is a product failure.

**Given** a generated-API smoke seeks a successful evidence verdict
**When** state evidence is read
**Then** it proves both the persisted event and the corresponding persisted read-model/query-state end result through bounded production-path read-back
**And** missing, unreadable, stale-presence-only, or partial evidence returns `state-evidence-unavailable` or the distinct state-evidence failure instead of success.

**Given** human or JSON output is emitted
**When** external tool text enters the report
**Then** categories include `environment`, `aspire`, `dapr`, `generated-api`, `state-evidence`, and `next-action`, with distinct exits for success, blocked environment, topology absence, product failure, and state-evidence failure
**And** centralized redaction preserves safe scheme/context while removing secrets, compact JWTs, non-local identities, emails, concrete tenant/user IDs, private addresses, and raw traces.

**Given** Story 3.10 validation runs
**When** Bash syntax/tests, redaction/classification tests, Testing.Integration, AppHost regression, Release build, blocked-environment mutation, and an available live topology execute
**Then** argument parsing, exit precedence, temp cleanup, support-safe diagnostics, endpoint discovery, sidecar readiness, generated API behavior, and required persisted evidence pass without solution-level `dotnet test`
**And** exact environment blockers are retained when the live gate cannot run.

### Story 3.11: Validated Central Package Catalog Refresh

As a Hexalith release maintainer,
I want every central NuGet catalog row audited and updated only through compatibility-proven rollback groups,
So that all consumers inherit the latest validated compatible set from one reproducible authority.

**Requirements coverage:** Supports primary FR21, FR22, and FR25; primary NFR9; supporting NFR10 and NFR16.

**Architecture constraints:** AD-11 and AD-12; live discovery is time-varying, while the checked-in audit contract and release validation are deterministic.

**Dependencies:** Completed Story 3.5 ecosystem catalog migration and a complete Builds inventory.

**Historical reconciliation:** Retained as Story 3.11 and recorded as done. The frozen packet binds Builds `9dc0fe1ffbf33269fddf195fd12317def86728f0`, EventStore `caef47fcff54ade19f50cf752c25aeb74e639afa`, audit SHA-256 `507496549651a66f17dac221b2632b5ff9c5f4eb40055fbfeafcfd3c93e9bffa`, 284 package rows, 139 families, and five changed rollback groups: IdentityModel, bUnit/AngleSharp, Aspire DAPR hosting, Scriban, and SonarAnalyzer.

**Acceptance Criteria:**

**Given** Story 3.5 is incomplete or the evaluated Builds catalog is not authoritative and non-empty
**When** Story 3.11 activation is evaluated
**Then** no catalog-wide refresh is accepted
**And** partial local version changes cannot substitute for the prerequisite.

**Given** configured NuGet sources and the evaluated catalog
**When** the live freshness audit runs
**Then** every unique row records package ID, current version, stable and applicable prerelease candidates, per-source listing/resolution state, family, disposition, evidence, catalog revision, and zero-offset UTC timestamp
**And** duplicates, omissions, orphan families, output collisions, ambiguous sources, or incomplete counts fail closed.

**Given** a compatible stable update is available
**When** its disposition is selected
**Then** the latest validated stable version is preferred, while intentional prerelease channels, major changes, stable/prerelease transitions, and SDK/framework-coupled updates require explicit proof
**And** no version is guessed from incomplete search results.

**Given** packages share a Hexalith version property or compatibility family
**When** an update is accepted
**Then** every family member, relevant non-CPM exception, representative consumer, and rollback instruction agrees within one reviewable group
**And** IdentityModel/Microsoft.Identity.Web, bUnit/AngleSharp, Aspire/DAPR, and other coupled rows cannot be split silently.

**Given** a candidate is absent, unlisted, unresolved, older than the current pin, or lacks compatibility evidence
**When** the audit disposes it
**Then** the current compatible version is retained with source diagnostics, rationale, and a concrete recheck/removal trigger
**And** OpenAPI remains on proven 2.x, SourceLink is not downgraded, Tenants changes require its release owner, and Azure Monitor/StackExchange.Redis candidates remain unaccepted until their stated proofs pass.

**Given** the checked-in audit is validated offline
**When** catalog, per-source, family, exception, and workflow contracts are checked
**Then** every row reconciles to the evaluated catalog and accepted dispositions require listed evidence from every configured source
**And** fixture suites cover paging, large prerelease identifiers, absent/unlisted packages, unresolved sources, metadata invariants, family splits, and output/catalog collisions.

**Given** accepted rollback groups are applied
**When** Builds and EventStore validate from fresh package-mode restores with NuGet audit enabled
**Then** central/authoritative/consumer/exception/DAPR validators, Builds solution/tests, EventStore Release build, Contracts, SignalR, Admin UI, AppHost, REST generator, Server, release-package, and documentation-version checks pass
**And** each changed family can be reverted independently without local consumer version authority.

**Given** the frozen packet contains 284 rows
**When** a package or family is added after its audit timestamp
**Then** it is routed to a named follow-up unless the owner explicitly supersedes and reruns the complete packet
**And** the accepted inventory cannot expand implicitly during review.

**Given** completion is requested
**When** exact identities, results, and authority are reviewed
**Then** 13 accepted rows in five groups, 271 retained rows, eight feed-missing retained IDs, one configured source, validation results, rollback boundaries, and all retained exceptions are recorded
**And** Administrator's dated Builds-maintainer and EventStore-maintainer approvals bind only the exact approved commits and authorize no package publication.

### Story 3.12: Multi-Platform EventStore Container Publishing Correction

As an EventStore release owner,
I want the shared release path to publish an exact two-platform OCI index,
So that an immutable corrective release can restore the required container shape without overwriting a failed historical release or broadening the governed package scope.

**Requirements coverage:** Supporting FR22 and FR25 as a corrective release; primary FR22 ownership stays with Story 3.6 and primary FR25 ownership with Story 3.7. Re-proving a corrected publication does not re-establish either requirement. Supporting NFR9, NFR11, NFR16, and NFR17.

**Architecture constraints:** AD-11, AD-12, and AD-22; publication is an externally visible, authority-bearing mutation and all registry evidence is bound to immutable raw bytes and digests.

**Dependencies:** Completed Stories 3.6 and 3.8 establish the 14-package manifest and thin shared-workflow caller; the independently governed Story 1.20 packet consumes only observed evidence.

**Historical reconciliation:** Retained as Story 3.12 and recorded as done. Release v3.75.0 remains the immutable single-platform failure fixture. Partial release v3.77.1 remains permanently quarantined. Under durable authority comment `5016454096`, release v3.77.2 bound source `77a9a442c0e6d0408957888e10c3a9accd634c99`, Builds `9ec0a032d785dd0abdc14276e8784d6fdd826fd0`, workflow run `29694935552`, evidence artifact `8444768158`, and OCI index digest `sha256:db3ab41e187efc0de397fd1205660a0f685e2c94ecd8f4a8f1843ac567056bf6`. Later runtime-disposition stories do not reopen or reinterpret this completed publishing correction.

**Acceptance Criteria:**

**Given** v3.75.0 is used as regression evidence
**When** the shared OCI validator evaluates its immutable registry bytes
**Then** its single `linux/amd64` manifest and absent `linux/arm64` descriptor fail the exact-index contract deterministically
**And** no v3.75.0 package, tag, manifest, registry object, or observed 14-package hash is overwritten or reclassified.

**Given** the shared Hexalith.Builds publisher prepares an EventStore release
**When** the one approved `eventstore` mapping is published
**Then** native .NET SDK container support produces exactly `linux/amd64` and `linux/arm64` children beneath an OCI image index
**And** a single, missing, duplicate, extra, variant, blank, or `unknown/unknown` platform fails closed.

**Given** the version tag resolves to an index
**When** immutable validation runs
**Then** the untouched index bytes hash to the registry digest, each descriptor and config resolves by digest with matching size and media type, and every config OS/architecture agrees with its descriptor
**And** tag/digest disagreement, malformed data, unresolved content, or any digest, size, media-type, or platform mismatch fails the release gate.

**Given** both platform children are available
**When** bounded release smoke executes
**Then** each immutable child digest starts and passes the same loopback `/alive` contract, followed by deterministic cleanup
**And** emulation/setup failure, image-start failure, and liveness timeout remain distinct non-pass outcomes with support-safe evidence.

**Given** the first NuGet or registry mutation is requested
**When** release preflight evaluates authority
**Then** an authenticated, durable, unexpired release-owner record binds the repository, new version, source SHA, registry repository, exact platform set, approved Builds execution identity and helper hashes, owner, rationale, timestamp, and validity window
**And** planning approval, story approval, tag existence, or a prior authority record cannot authorize the mutation or be replayed for a different identity.

**Given** a release attempt publishes only part of its governed identity or later smoke fails
**When** retry or disposition is considered
**Then** the partial release remains immutable and non-authorizing, as demonstrated by quarantined v3.77.1
**And** a retry requires a fresh semantic version, destination-absence proof, and separately bound authority rather than tag or artifact replacement.

**Given** corrective release v3.77.2 completes
**When** its evidence bundle is independently inspected
**Then** exactly the 14 manifest-governed package IDs share version `3.77.2`, package payloads and signatures verify, only the EventStore container is published, the exact two child configs match their descriptors, and both digest-pinned smokes pass
**And** the retained evidence artifact and raw index independently reproduce the recorded package/container identity.

**Given** v3.77.2 evidence is handed to another story
**When** that story considers approval, deployment, or migration
**Then** it independently revalidates the evidence and its own owner, runtime, limitations, and authorization gates
**And** Story 3.12 does not modify Parties or Tenants, approve G5, authorize consumer migration, or manufacture deployed-runtime parity.

### Story 3.13: v3.94.1 Deployed Runtime Evidence Disposition

As an EventStore release owner,
I want the immutable v3.94.1 candidate reviewed and disposed through one content-bound evidence envelope,
So that its proven provenance defect is retained as rejected and non-authorizing while positive deployed-runtime parity remains owned by a successor story.

**Requirements coverage:** Supports FR36; primary NFR12 and NFR16; related release integrity under NFR9.

**Architecture constraints:** AD-11, AD-12, and AD-22; a complete negative disposition can close this evidence story but cannot mark a capability available or select a deployed identity.

**Dependencies:** Completed Stories 1.20 and 3.12 are immutable historical inputs only. Story 3.13 can complete independently of and in parallel with Story 3.14; it has no dependency on the corrective release.

**Planning reconciliation:** The stale positive-v3.94.1 title and outcome are superseded. The retained lineage is source `80d12ef5eee71a9fe3ea7be51171da4a71b69a28`, release `v3.94.1`, and all 14 manifest packages at version `3.94.1`; its immutable review-subject digest is `6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97`.

**Acceptance Criteria:**

**Given** the existing v3.94.1 evidence tree is the disposition input
**When** the envelope is assembled
**Then** every retained evidence byte, checksum, package identity, workflow fact, raw OCI index/child/config object, and Production runtime observation remains unchanged and content-bound to the existing review subject
**And** no registry readback, package download, runtime smoke, or subject regeneration is required unless independent verification finds a retained checksum mismatch.

**Given** the v3.94.1 lineage is evaluated
**When** its exact config provenance and authority state are recorded
**Then** the literal malformed value `https` remains recorded for `org.opencontainers.image.source`, `.url`, and `.documentation`, the revision label remains absent, and `deployment_authorized` remains `false`
**And** none of those failed facts may be omitted, normalized, reinterpreted, or reported as passing.

**Given** the machine-readable disposition is emitted
**When** its story-completion shape is validated
**Then** it contains `candidate: v3.94.1`, `candidate_disposition: rejected-non-authorizing`, `deployed_runtime_parity: unavailable-for-v3.94.1`, `selected_deployed_identity: null`, and `deployment_authorized: false`
**And** any pass outcome, non-null selected identity, authorized deployment, omitted defect, or mixed lineage fails closed.

**Given** a retained fact is missing, inconsistent, mutable-only, checksum-invalid, or drawn from another release
**When** the disposition verifier recomputes the evidence relationship
**Then** the envelope is rejected with a support-safe diagnostic and a concrete remediation or revalidation trigger
**And** a complete negative disposition never substitutes for Story 3.15 or closes positive FR36 deployed-runtime parity.

**Given** the disposition envelope and canonical subject are unchanged
**When** human acceptance is collected
**Then** exactly the authenticated EventStore owner, Release owner, and Test Architect each provide a verifiable receipt binding identity, role, the recomputed subject digest, explicit `rejected-non-authorizing` outcome, successor-work boundary, and valid timestamp
**And** the platform-owned verifier checks each receipt against the packet-bound owner-role registry; self-declared roles, free-form approval, stale receipts, release authority, story approval, and this planning approval are not receipts.

**Given** all envelope checks and all three receipts pass
**When** Story 3.13 is marked done
**Then** the retained result still selects no image, authorizes no deployment or consumer migration, and leaves positive deployed-runtime parity open for Story 3.15
**And** it does not reopen Stories 1.20 or 3.12, authorize Parties 8.6 or G5, mutate v3.94.1, or create a dependency between Stories 3.13 and 3.14.

### Story 3.14: Corrective OCI Provenance Release

As an EventStore release owner,
I want a new semantic release whose package, workflow, OCI graph, and config provenance bind to one exact source SHA,
So that Story 3.15 can independently validate a deployment-grade candidate without mutating v3.94.1.

**Requirements coverage:** Supporting FR22 and FR25 as a corrective release; primary FR22 ownership stays with Story 3.6 and primary FR25 ownership with Story 3.7. Re-proving a corrected publication does not re-establish either requirement. Supports FR36; primary NFR9, NFR11, NFR16, and NFR17.

**Architecture constraints:** AD-11 and AD-12, with the release identity and authority boundaries required by AD-22. EventStore remains a thin release caller; label emission and raw-config validation are owned by the EventStore release configuration and the SHA-pinned shared Builds publisher/validator.

**Dependencies:** Completed Stories 3.6, 3.8, and 3.12 provide the manifest, workflow, and exact-platform publishing foundations. Story 3.13 may proceed independently and is not a prerequisite.

**Acceptance Criteria:**

**Given** the v3.94.1 provenance defect is the regression input
**When** focused release-contract tests inspect emitted image configs before any publisher or release-configuration correction
**Then** they reproduce the literal `https` URL-label values and absent revision defect
**And** property evaluation, a hand-authored summary, or a mocked pass cannot substitute for inspecting emitted raw config bytes.

**Given** the owning release layers are corrected
**When** either platform config is inspected
**Then** both configs contain the same exact `org.opencontainers.image.source` absolute public HTTPS EventStore repository URL, absolute public HTTPS `.url` and `.documentation` URLs, exact 40-character release-source `.revision`, and exact semantic `.version`
**And** a missing, blank, malformed, divergent, or identity-inconsistent label fails the shared raw-config release gate.

**Given** v3.94.1 remains retained failed evidence
**When** corrective publication is prepared
**Then** a genuinely new semantic version and absent external destinations are required
**And** no v3.94.1 tag, package, index, child, config, or release record is deleted, overwritten, repointed, or reclassified.

**Given** an external release is ready
**When** its exact workflow run and attempt are selected but before the first package, tag, release, or registry write
**Then** an authenticated, durable, unexpired, one-use release-owner authority is reserved to that run/attempt and binds repository, semantic version/tag, source SHA, registry/repository, exact 14-package inventory, `linux/amd64` and `linux/arm64`, publisher/workflow/validator revisions, owner, rationale, timestamp, and validity window
**And** every attempted write must match the record exactly; missing, expired, replayed, consumed, unreserved, or mismatched authority fails closed before mutation.

**Given** an authorized corrective release executes
**When** artifacts are published
**Then** exactly the 14 IDs in `tools/release-packages.json` are published at the new version and only `eventstore` is published as one OCI index with exactly one direct child for each required platform
**And** no Dockerfile, runtime behavior change, package/container inventory change, local package authority, or unrelated credential/signing/SBOM/attestation expansion is introduced.

**Given** publication or validation fails after any external write
**When** retry is considered
**Then** the partial identity remains immutable and non-authorizing with its attempted writes and causal failure recorded
**And** retry requires another new version, destination-absence proof, and newly reserved one-use authority rather than deletion, overwrite, tag movement, or replay.

**Given** the corrective publication completes
**When** independent release validation reads retained package and registry bytes
**Then** every package ID/version/SHA-256, raw index/child/config digest and size, media type, exact platform, provenance label, and bounded Production smoke is re-derived and consistent with the exact workflow run/attempt, workflow revision, Builds execution SHA, source SHA, manifest digest, release tag, authority digest, and index digest
**And** environment/emulation failure remains distinct from product failure but neither is a pass.

**Given** release evidence is encoded
**When** the canonical `ReleaseIdentity` is emitted
**Then** the single versioned `ReleaseEvidenceCodec` produces retained UTF-8 canonical bytes binding the full repository/version/source/workflow/Builds/authority/package/OCI/smoke graph and records its codec identity, schema/version, and verifier-content digest
**And** hashing reserialized data, using another codec, trusting labels alone, or copying pass flags cannot establish that identity.

**Given** the complete corrective packet is handed to Story 3.15
**When** Story 3.14 completes
**Then** it supplies immutable evidence for independent exact-lineage validation but selects no deployed identity
**And** it authorizes no deployment, consumer migration, Parties 8.6, G5, or cross-repository infrastructure removal.

### Story 3.15: Corrected Deployed Runtime Parity Closure

As an EventStore release owner,
I want the Story 3.14 release independently mapped and accepted as one exact deployed-runtime lineage,
So that operators have a positive deployment-grade identity without relying on or splicing evidence from v3.94.1.

**Requirements coverage:** Primary FR36-C2 (deployed-runtime parity) and NFR12; supporting NFR9, NFR11, and NFR16.

**Architecture constraints:** AD-11, AD-12, and AD-22; this evidence-only closure establishes availability and an immutable selected identity but grants no deployment or consumer-mutation authority.

**Dependencies:** Only completed Stories 1.20 and 3.14. Story 3.13's v3.94.1 rejection is historical negative evidence, not a prerequisite or a source of facts for the new lineage.

**Acceptance Criteria:**

**Given** the Story 3.14 packet and trusted workflow/archive sources are available
**When** Story 3.15 derives the candidate identity
**Then** one exact `ReleaseIdentity` binds repository, semantic version/tag, source SHA, workflow run/attempt and revision, Builds execution SHA, one-use release-authority digest, package-manifest digest, every package ID/version/SHA-256, registry/repository, OCI index/child/config digest chain, provenance labels, and smoke-evidence digest
**And** every edge is independently derived from trusted workflow facts and retained raw bytes rather than labels, hand-authored mappings, inherited assertions, or Story 3.14 pass flags.

**Given** the canonical `ReleaseIdentity` bytes are evaluated
**When** the evidence codec and verifier are checked
**Then** the packet uses the single versioned `ReleaseEvidenceCodec`, records its schema/version and verifier-content digest, and hashes the exact retained UTF-8 canonical bytes without reserialization
**And** any alternate codec, byte change, digest mismatch, ambiguous encoding, or unverified producer fails closed.

**Given** source and package parity are evaluated
**When** the release inventory is independently downloaded and hashed
**Then** exactly the 14 manifest-governed package IDs share the selected semantic version and map through the exact release workflow and authority to the one source SHA
**And** any missing, extra, mutable-only, unavailable, inconsistent, or cross-lineage package fact rejects the candidate.

**Given** container and runtime parity are evaluated
**When** raw registry objects and Production evidence are independently inspected
**Then** the selected identity is the validated OCI index digest, its raw bytes map to exactly the `linux/amd64` and `linux/arm64` children/configs, both configs carry the identical valid release-bound provenance set, and each platform passes the same bounded support-safe smoke
**And** an observed running index, child, or config maps to the selected index only through that recorded immutable chain; tag resolution, ancestry, compatibility, or an unrecorded chain member never proves identity.

**Given** any identity, evidence, authority, or runtime fact is absent, expired, mutable-only, inconsistent, checksum-invalid, or drawn from v3.94.1 or another lineage
**When** closure is evaluated
**Then** `deployed_runtime_parity` remains unavailable, no deployed identity is selected, and a support-safe blocker plus rerun trigger is recorded
**And** no partial pass or prior human approval can override the failed technical result.

**Given** all independent technical checks pass
**When** the canonical review subject is created
**Then** its exact canonical bytes contain the `ReleaseIdentity` SHA-256 digest, selected OCI index digest, release-authority digest, explicit `deployed_runtime_parity: available` outcome, and the SHA-256 digest of every retained evidence object used by the decision
**And** missing references or any transitive identity/evidence change alters the recomputed subject digest and invalidates every receipt.

**Given** the canonical subject is unchanged
**When** acceptance is collected
**Then** exactly the authenticated EventStore owner, Release owner, and Test Architect each submit a verifiable receipt recording identity, role, the packet's recomputed subject digest, explicit positive-parity outcome, and valid timestamp
**And** the platform-owned verifier validates every signature or immutable approval identity against the packet-bound owner-role registry; self-declared roles, copied booleans, free-form approval, release authority, planning approval, and unverifiable receipts fail closed.

**Given** all technical evidence and the three bound receipts pass
**When** Story 3.15 completes
**Then** `deployed_runtime_parity` is `available` and the exact validated OCI index digest is recorded as the positive deployed identity
**And** Stories 1.20 and 3.12 remain closed, v3.94.1 remains rejected, and Epic 3 may close only after this result and all other Epic 3 stories are complete.

**Given** a consumer later proposes local infrastructure removal or deployment
**When** it cites Story 3.15
**Then** this packet may be used as immutable EventStore evidence but does not itself authorize either action
**And** deployment requires its own authority, while consumer removal requires the separate authenticated Consumer-owner receipt bound to that consumer repository/commit, packet subject, capability catalog, applicable-mode matrix, and exact removal subject; Parties 8.6 and G5 remain outside this story.

**Current reconciliation (2026-09-26):** By dated owner decision (`sprint-change-proposal-2026-09-26.md`), Story 3.15 is `done` for FR36-C2 evidence validation only: subject `66be1b4a23d377db6af3cdae3972bc94fbd2fa8e44d180be1a1ff86a222ea9b6`, 3/3 receipts, retained validator exit 0, selected index `sha256:4b1410852b11be3bcaebf8f2e6277c1d30ce13a19f48cf0df86ed93646d709c3`. Both owner roles map to one account and the Test Architect record is self-attested, so this is not three-party review. G-RUNTIME-PARITY and G-HIGH-RISK stay blocked; Story 9.2 owns G-HIGH-RISK. The story reopens to `in-progress` on validator failure, subject re-mint, or a G-HIGH-RISK Assurance Control evaluation that rejects the evidence. Epic 3 stays `in-progress` for Story 3.16 and backlog Story 3.17; the added boundary work does not change the existing technical/historical evidence.

### Story 3.16: Latest-Compatible Dependency And Root Submodule Refresh

As a platform maintainer,
I want the shared NuGet catalog and root-declared submodule revisions refreshed from authoritative upstream evidence,
So that current development uses the latest compatible dependency set without weakening reproducibility or overwriting in-flight work.

Requirements coverage: Supporting FR19 and FR21 as scheduled maintenance; primary FR19 ownership stays with Story 3.3 and primary FR21 ownership with Story 3.5. A refresh re-exercises those requirements and cannot independently close either. Supporting NFR9, NFR11, and NFR12.

Architecture constraints: AD-1, AD-9, AD-11 through AD-13 and PRD §8.4. Before accepting an infrastructure dependency change, consult Story 3.17’s inventory and PRD §8.4; a catalog upgrade cannot establish an exception or introduce a direct provider integration. Builds remains the sole NuGet version authority; stable, prerelease, framework-coupled, and major families move only with compatible evidence; root gitlinks use exact reachable commits; nested submodules are excluded.

Dependencies: Completed Story 3.11 supplies the audit and validation contract but remains immutable. Existing Story 3.13 through 3.15 evidence remains bound to its original identities. Current unrelated Story 1.21 work must be preserved.

Current reconciliation: The 2026-08-20 live audit evaluated 284 rows, identified 43 stable-pin and four prerelease-channel candidates across 15 audit families, and left seven source-unresolved IDs retained. All seven checked-out root submodules matched then-current upstream main; only the parent Builds and Tenants gitlinks differed, and those advances were already present in the working tree.

Acceptance Criteria:

Given Story 3.16 implementation begins
When repository and source preflight runs
Then it records the current EventStore branch, status, remotes, recent history, exact parent gitlinks, each root submodule status/revision/upstream main HEAD, configured NuGet sources, catalog revision, and unrelated modified paths
And it preserves every pre-existing change, performs no nested initialization or update, and stops before overwriting or absorbing another story’s work.

Given the Builds catalog is audited
When live NuGet V3 registration and flat-container evidence is collected
Then every evaluated package row records current version, latest listed stable and prerelease candidates, listing state, source result, family, disposition, rollback group, rationale, evidence, and removal trigger
And missing, unlisted, or unresolved results never cause a guessed version, downgrade, omitted row, or false latest claim.

Given a stable pin has a newer stable candidate
When selection is proposed
Then the latest listed stable candidate is tested as the default
And any retained older version is accepted only as the latest validated compatible version with exact incompatibility evidence, an accountable owner, and a concrete recheck trigger.

Given an intentional prerelease pin has a newer prerelease candidate
When selection is proposed
Then it advances within the intentional channel as one compatible family
And it neither falls back to an older stable version nor crosses to another channel without explicit architecture and consumer evidence.

Given a family is coupled by SDK, runtime, compiler, adapter, UI, or test-host behavior
When any member changes
Then all required family rows and non-CPM exceptions align in one rollback-safe unit and representative consumers pass
And partial family upgrades, mixed AppHost SDK/package versions, or isolated major bumps are rejected.

Given Microsoft.OpenApi 3.x, xUnit 4.x, Roslyn 5.9, Aspire 13.5, or another major/framework-coupled candidate is considered
When compatibility validation runs
Then compile-time, runtime, generated-output, discovery/execution, package-mode, and public-surface effects applicable to that family are proved and required source adaptations are included
And version recency alone cannot override the existing ASP.NET Core OpenAPI, compiler-host, test-adapter, or AppHost contracts.

Given the accepted catalog is written
When Builds governance runs
Then central-version, authoritative-catalog, exception, Dapr, live-audit schema, offline-audit, family, and consumer-authority validators pass and the checked-in audit binds the exact Builds revision and validation results
And no PackageReference version is added to EventStore or another consumer project.

Given EventStore and in-scope root consumers evaluate the accepted catalog
When Debug/source and Release/package modes restore, build, test, generate, pack, and inspect dependency graphs
Then affected AppHost, Server, Contracts, generator, Admin UI, FrontComposer, Tenants, Memories, and release-package boundaries pass with warnings as errors and NuGet audit enabled
And a source-only success, stale assets file, skipped test lane, or one representative project cannot establish compatibility.

Given root submodule revisions are refreshed
When authoritative upstream main HEADs are resolved again immediately before application
Then each of the seven root gitlinks is either already equal or advances to the exact validated reachable revision, with Builds pointing to the accepted catalog commit
And no nested submodule, unrelated gitlink, detached unpushed commit, recursive update, remote-tracking guess, or local content change is silently included.

Given package or gitlink validation fails
When rollback is required
Then only the affected package family or gitlink group is reverted to its recorded before identity and validation is rerun
And frozen release/evidence packets, unrelated working-tree changes, and other accepted groups remain untouched.

Given Story 3.16 completion is requested
When final evidence is assembled
Then it binds exact before/after catalog rows, retained exceptions, configured-source results and UTC time, Builds/EventStore/submodule SHAs, commands/results, package and gitlink rollback groups, documentation snapshots, limitations, and named Builds/EventStore maintainer approvals
And it performs or implies no NuGet publication, deployment, nested-submodule action, commit, push, merge, or rewrite of Story 3.11 or Story 3.13 through 3.15 evidence without separate authority.

<!-- Epic 3 story set includes Story 3.16 maintenance and backlog Story 3.17 boundary inventory/enforcement. -->

### Story 3.17: Dapr Boundary Inventory And Enforcement

As a maintainer,
I want runtime infrastructure dependencies mapped to Dapr capabilities or explicit exceptions,
So that new work cannot silently introduce provider coupling.

**Requirements coverage:** Supporting FR5, FR8, FR32, FR34, NFR12, NFR17 and PRD §8.4; existing primary owners/readiness debt remain unchanged.

**Architecture constraints:** AD-1, AD-3, AD-9, AD-11, AD-12; preserve actor ownership and 6.6’s stricter Dapr-only/product-evidence rules.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**UX coverage:** No UI change; safe diagnostics and unchanged transport/tenant/freshness contracts.

**Dependencies:** Approved boundary policy and existing Contracts architecture/packaging evaluation lane (`DependencyModeEvaluationTests.cs`). Consume the current scoped 2.13/8.6 decisions and selected 8.12 qualification requirements without blocking initial module inventory/guard work or creating cycles; concrete profile execution remains Platform-owned. Story 3.16 consults this inventory/policy before accepting infrastructure dependencies.

**Current reconciliation:** Backlog. The published guide/register are preliminary and unqualified; the register retains the scoped 2.13 SignalR Redis and deferred 8.6 Azure decisions, while the final evaluated inventory/guard and unresolved module/profile qualification remain undelivered. Story 1.11’s domain scans do not enforce this whole-platform boundary. See the [actionable story specification](../implementation-artifacts/3-17-dapr-boundary-inventory-and-enforcement.md). On 2026-11-25 the owner authorized the module-owned inventory and guard slice (AC1–AC6) under AD-12. It enumerates every reachable actor-state write path as unqualified rows for Story 4.16 AC2. Profile qualification remains Platform-owned. Append-protection rows remain unresolved until a qualified capability exists.

**Acceptance Criteria:**

**Given** production libraries, hosts, samples and generated-host inputs
**When** Debug/source and Release/package graphs and supported configuration branches are evaluated
**Then** direct/transitive package/project integrations, effective/linked/conditional/generated compilation inputs, runtime assets, call sites and credentials/configuration are inventoried with provenance and exact paths
**And** catalog entries, namespace/name scans or test-folder assumptions alone cannot supply runtime coverage; gaps/stale assets stay unresolved.

**Given** a runtime infrastructure operation
**When** the inventory row is recorded
**Then** it binds required guarantees, Dapr API/component/profile, exact versions, qualification evidence/disposition, owner/story and review/removal trigger, including raw provider HTTP and configuration-based integration
**And** tooling/provisioning/public transport/telemetry are purpose-classified without leaking provider authority into runtime or accessing private actor storage.

**Given** the final inventory and exception schema
**When** the existing Contracts architecture/packaging guard runs
**Then** it deterministically rejects prohibited dependencies/call sites/configuration and invalid, stale or overbroad exceptions, requiring exact operation/path, gap evidence/alternatives, owner, architecture decision and review/removal trigger
**And** no global provider-namespace or test-folder exemption can reach shipped runtime inputs.

**Given** isolated database/broker, transitive/linked/generated-provider, direct-provider HTTP and application-credential fixtures
**When** the guard runs
**Then** each prohibited fixture fails, while valid Dapr and narrowly scoped tooling/synthetic accepted-exception cases pass only their intended scope
**And** moving/packing a test file into runtime or expanding exception paths fails; synthetic fixtures create no production exception.

**Given** supported profiles and provider configuration
**When** credential/call-site flow is inspected
**Then** application provider credentials and direct HTTP/SDK fallback are prevented wherever Dapr supplies the operation
**And** AppHost provisioning and deliberate fault injection remain bounded and cannot leak into shared clients, generated hosts or runtime assets.

**Given** the guard/inventory are published
**When** conformance and limitations are reported
**Then** guide/register, evaluated denominator, exact commands/results, representative negatives and unresolved owned 2.13/8.6 work agree
**And** dynamic/native/reflection/external-package/configuration/egress analysis limits are explicit; static checks cannot establish full network enforcement or whole-runtime conformance while unresolved rows remain.

### Story 3.18: Public-Surface Compatibility Baseline And Release Gate

As a release owner,
I want every public EventStore surface inventoried and baselined, with the SemVer policy enforced in the release lane,
So that no release can break consumers silently.

**Requirements coverage:** Primary OR22, gate G-COMPAT, and NFR12's expanded public-surface inventory slice. Supporting: Story 2.15 compatibility classifications and Story 3.17.

**Architecture constraints:** AD-11.

**Dependencies:** The gate owner authorizes the scope of corrective work in the Story 3.18 spec under AD-12 and PRD §0.

**Acceptance Criteria:**

**Given** the manifest-governed release package set
**When** the inventory is generated
**Then** a manifest lists every public surface of each package, with source/binary API and wire baselines
**And** an omitted package or surface fails.

**Given** a change to a public surface
**When** the release-lane command bound by this story runs
**Then** SemVer, deprecation, and removal policy checks pass or fail against the baselines
**And** an incompatible change passes only with an approved SemVer-major proposal, which does not waive inventory, migration, or evidence.

**Given** representative consumers that reference packages only
**When** they build and run against the candidate
**Then** they pass
**And** approval uses the G-HIGH-RISK Assurance Control at its computed level.

**Given** the public Testing.Integration stream reader, descriptor endpoint/credential bindings and Admin actor lookup result/source semantics change under the Dapr/Platform ownership correction
**When** compatibility is classified before implementation and then validated against representative package-only consumers
**Then** exact affected signatures, returned metadata, endpoint meaning, failure behavior, lookup-source values and serialized payloads are inventoried; existing general SemVer/deprecation/removal rules govern every incompatible change
**And** no provider-dependent compatibility shim, fabricated legacy metadata, silent endpoint reinterpretation, forced package/catalog update or broadened actor-state grant is accepted as migration; unresolved compatibility keeps the affected implementation/release blocked.

**Current reconciliation (2026-11-20):** Story 3.18 remains backlog. Release preparation already runs the assembly API comparison against signed 4.2.0 baselines for all 14 manifest packages, resolving an isolated package-only reference context for each. Extend that lane to cover the remaining source, generated and wire surfaces, representative consumer builds and runtime behavior, migration rules, and exact-candidate assurance required by G-COMPAT.

### Story 3.19: Publication Authority Record And Canonical Production Profile

As a release owner,
I want release availability and production promotion recorded as authenticated, predecessor-bound records over one canonical production profile,
So that no evidence result is ever relabelled as release or promotion authority.

**Requirements coverage:** Primary FR36-C3, OR29, and gate G-PUBLICATION-AUTH.

**Architecture constraints:** AD-26 (`[ADOPTED]` 2026-11-29) and AD-11.

**Dependencies:** Adopted AD-26 production target (`2026-11-29`); Story 5.7 for the production component contents; Story 3.15 (`done` for FR36-C2); a GitHub PR with required green CI checks on the exact commit SHA and explicit maintainer approval and merge under AD-11/AD-12. **Issue-step prerequisites** (`sprint-change-proposal-2026-10-07-architecture-routing.md`): the build step does not wait for them, but no `release-available` or `production-promoted` record is issued until each is met. They are Story 3.21 (DAPR runtime pin and Kafka qualification); Story 4.16 (Path C1 PostgreSQL trigger + `StateRevision` + DB role isolation); Story 7.22 (restore posture including scheduler state); Story 5.13 (activated route and idempotency catalog digests); and `ReleaseEvidenceCodec`, which the Hexalith.Builds owner delivers in the SHA-pinned shared Builds publisher/validator and EventStore consumes at a pinned gitlink.

**Acceptance Criteria:**

**Given** `deploy/dapr/production-profile.yaml` authored as the single production-profile inventory slot
**When** the validator bound by this story runs
**Then** it computes the canonical-byte SHA-256 of that file and requires it as the complete production-profile inventory
**And** it rejects absent, under-declared, unknown, or self-only profiles.

**Given** the Publication Authority Record schema
**When** a record is validated
**Then** it requires one valid predecessor-bound state chain with issuance, expiry, revocation, and invalidation
**And** existing candidate-publication evidence cannot be recorded as `release-available` or `production-promoted`.

**Given** the pinned Hexalith.Builds gitlink
**When** the publication-authority validator resolves `ReleaseEvidenceCodec`
**Then** a missing codec, or one whose identity differs from the pinned Builds publisher/validator, fails every record beyond `evidence-validated` with a named cause
**And** EventStore never re-implements the codec.

**Given** the build steps are complete
**When** maintainers authorize records for their exact immutable subjects via merged GitHub PRs with required green CI checks and explicit maintainer approval
**Then** EventStore's evidence-validated and release-available records bind its exact qualified server/package subject, while a Platform-composed `platform/eventstore` image starts a new Platform subject at `built` and its Platform-issued release-available/production-promoted records bind the eligible server/package, extension, catalog, runtime, resolved profile and rendered-deployment digests
**And** Story 3.15 and all existing records remain on their original subject; no container receipt or unrelated package authority transfers to a composed subject. Composed-host availability requires explicit maintainer PR approval of the subject and issuer split and of the extension API, with required green CI and independent peer review once there are two or more human maintainers. Story completion, AD-26 adoption and every issue-step prerequisite remain mandatory. The validator reports truthful FAIL when a prerequisite is missing.

**Given** the agreed EventStore/Platform template and per-release binding contract
**When** Platform generates a complete value-free resolved profile candidate
**Then** the deployment owner publishes accepted canonical bytes through PR and release review at EventStore's sole `deploy/dapr/production-profile.yaml` slot, Story 3.19 validates the exact bytes, and Platform release/deployment records bind that same digest
**And** templates, partial bindings, development manifests and second profile files cannot substitute for the full actual app/component/physical target/runtime/issuer/catalog/restore/envelope inventory.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md` as the FR36-C3 owner required by OR29. Issue-step prerequisites named 2026-10-07 by `sprint-change-proposal-2026-10-07-architecture-routing.md`.

**Current reconciliation (2026-11-29):** In progress. The publication-authority v2 evaluator checks the `[ADOPTED]` AD-26 status and verifies exact PR and CI evidence for each predecessor in authenticated evaluation. Promotion still requires genuine Contracts bridge build-input proof, workload issuer approval under AD-36, the pinned Builds `ReleaseEvidenceCodec` and all technical prerequisites. Story 3.19 must still align `ProductionProfileValidator` with Kafka TLS endpoint schemes, deferred `pubsub.rabbitmq` and `pubsub.redis` rejection, and provider-neutral OIDC fields, then bind Platform's resolved inventory and passing 3.21/4.16/5.7/7.6/7.22 evidence.

### Story 3.20: Consumer-Removal Authority Manifest And Validator

As a consuming-module owner,
I want every consumer and every removal proposal registered and authorized against the promoted runtime,
So that no consumer removes local projection or query infrastructure without valid authority.

**Requirements coverage:** Primary FR36-C4, FR36-C5, OR24, and gate G-CONSUMER.

**Architecture constraints:** AD-22 and AD-26.

**Dependencies:** Story 3.19 supplies the publication and production-promotion authority. The gate owner records any scoped corrective authorization in the Story 3.20 spec under AD-12 and PRD §0.

**Acceptance Criteria:**

**Given** the machine-readable consumer-removal manifest generated for the bound source and removal subjects in CI
**When** CI runs `python3 tools/validate-consumer-removal-authority.py <manifest>` and Story 3.20 records the exact command, source and subject identities, manifest digest, pass/fail counts, result and CI run link in its Verification section
**Then** the manifest enumerates every root-declared or Phase-4-referenced consumer, whether or not removal is proposed
**And** each entry binds repository and commit, the canonical production-profile digest, mode matrix, removal-subject digest, PR and CI approval evidence, consumer-owner receipt, decision, issuance, validity, and invalidation.

**Given** a new consumer or removal proposal
**When** code changes are proposed
**Then** the consumer or proposal is registered first
**And** missing, unknown, under-declared, or self-only profile entries fail.

**Given** a consumer with no proposed removal
**When** `N/A` is recorded
**Then** the bound consumer diff proves no removal and both the consumer owner and the validator attest it
**And** a proposal can never be `N/A`.

**Given** Parties, which has an applicable removal proposal
**When** the manifest is first validated
**Then** Parties fails until its consumer owner issues a valid `consumer-removal-authorized` receipt
**And** a consumer may remove local infrastructure only with a valid receipt. The validator otherwise reports truthful FAIL in CI.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md` as the FR36-C4 and FR36-C5 owner required by OR24.

### Story 3.21: Production DAPR Runtime Pin And Durable Broker Qualification

As a deployment owner,
I want qualified durable-broker and Dapr runtime inputs that the shared Platform host rehearses on self-hosted Kubernetes,
So that the canonical production profile binds the exact qualified inputs under adopted AD-26.

**Requirements coverage:** Supporting FR32, FR34, NFR6, and NFR17. No primary FR or NFR claim. Owns the durable-broker and DAPR-runtime-pin inputs that AD-26 requires before any `production-promoted` record.

**Architecture constraints:** AD-26 (adopted production target and separate promotion qualification), AD-5 (append/conflict-protection re-proof on a runtime minor-version change), AD-8, AD-9, AD-12, AD-24, AD-31 and AD-34.

**Dependencies and ownership:** Story 3.17 accepts inventory rows. Gate-closing implementation requires a GitHub PR with required green CI on the exact commit SHA and explicit maintainer approval and merge under AD-11/AD-12. EventStore owns backend-neutral Dapr requirements, reusable contract tests, application assertions and evaluation of Platform qualification results; Platform owns concrete infrastructure composition and lifecycle, provider/component configuration and execution of local/CI qualification, disposable self-hosted Kubernetes rehearsal through its existing Story 4.17/shared-runtime work, and the later exact deployment/restore bundle. Builds owns CLI/runtime/control-plane catalog, embedded tool and runner alignment. EventStore's own AppHost/fixture proves repository behavior only; Platform tests consume its runner-owned descriptor. The adopted AD-26 decision selects Kafka as the production target. The PR and release review must bind the exact qualified broker and runtime with passing qualification CI and explicit maintainer approval before promotion. Sealed `.github/workflows/integration.yml` and `.github/workflows/ci.yml` pins change only through a planned Story 4.15 reseal; otherwise use the new non-promoting qualification workflow.

**Acceptance Criteria:**

**Given** the owner-approved Story 4.16 atomic conflict-protection scope
**When** runtime/component inputs are handed off for protected actor writes
**Then** the exact SDK/runtime/component capability supports mandatory revision comparison, create-once event identity, whole-batch rollback and authorized-erasure enforcement across applicable raw APIs, or is explicitly unresolved and ineligible for that mode
**And** the current candidate lock and broker-test results do not establish this missing capability; supported-Dapr delivery is a blocking dependency and selecting a private runtime build needs a separate owner decision. 4.16 retains actor integration/tests; this story retains runtime input qualification.

**Given** a candidate runtime of at least `1.18.3` and its independently compatible CLI
**When** runtime, CLI, embedded component, placement, scheduler and catalog/tool pins in CI, AppHosts and profile inputs are inventoried
**Then** exact immutable identities and loaded configuration bind the live qualification evidence
**And** below-floor or mutable production inputs fail; guide drift goes to Story 5.9. The owner-approved 2026-11-25 candidate target is Dapr runtime/control-plane `1.19.2`, CLI `1.19.1`, embedded components-contrib `1.19.2` and .NET SDK `1.19.1`. The 1.19.1 target, its lock and its broker results remain historical comparison inputs, not current conformance. The earlier Dapr `1.18.7` / CLI `1.18.2` / components `1.18.6` and RabbitMQ/Kafka observations remain historical comparison, not new-runtime conformance or production selection.

**Given** the owner-approved `pubsub.kafka/v1` successor scope
**When** the complete 12-scenario Kafka matrix executes in exclusively allocated disposable infrastructure
**Then** redelivery after subscriber failure, durable delivery/quarantine and failed diversion, retention/expiry, stable CloudEvent `id == MessageId` and deduplication, scopes, TLS, secrets/rotation, cancellation/backpressure and missing bindings have independently verified command-bound Dapr persisted readback and separate broker diagnostics
**And** technical qualification requires all 12 Kafka vectors to pass against the versioned Kafka-only (`diagnosticVersion: 2`) predicates approved on `2026-12-01` (`sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md`), including command-bound `min.insync.replicas=2` (`NOT_ENOUGH_REPLICAS`) attributable pressure rejection with non-vacuous zero acknowledged loss and bounded cancellation/recovery (`A1`), and dedicated-lifetime live old-publisher rotation with pre-rotation `< 2.5s` control, process/generation continuity, attributable `400–598` denial, stock broker `StandardAuthorizerData` `INFO` `DENY` audit witness, zero stale effects, and positive new-generation control (`B1-lean`; cold-cert revocation deferred to Phase B), aligned on tagged `Hexalith.Builds` `v6.12.2` (`C1`). Historical `diagnosticVersion: 1` locks and predicates remain unchanged. RabbitMQ is deferred pending separate qualification. Candidate-02 retains its 24-vector denominator and technical FAIL. Timeout/cancellation never establishes no effect. Preserve historical packets and all unrelated-container baseline identities/specifications. Disappearance, mutation, unlisted packet artifacts, missing observations, extra brokers or contradictory receipts fail capture integrity. Azure/AWS qualification is outside this slice.

**Given** an integrity-valid capture containing rejected guarantees
**When** the separately approved ES-DIAG slice is evaluated
**Then** a complete executed diagnostic capture may finish that slice while candidate qualification stays FAIL
**And** no capture-test pass, historical pass or `--allow-failures` result selects a broker or completes the parent story.

**Given** Platform's actual shared composition and the same qualified immutable candidate inputs
**When** Platform Story 4.17 executes its owned staging and disposable Kubernetes rehearsal
**Then** it binds server/node identity, rendered manifests/chart, admission/injection, mTLS/trust domains, DNS, native TLS/OpenBao grants and generations, exact topics/DLQ, storage restart, scheduler/placement and isolated restore, with applicable delivery/security/fault vectors and all target deviations retained
**And** local Docker/SQLite results and Platform startup alone never establish target-path or production proof.

**Given** adopted AD-26, a passing qualification CI result for all 12 Kafka vectors on the exact Dapr 1.19.2 candidate, the Story 4.16 capability proof and a passing Platform Story 4.17 rehearsal
**When** the PR and release review records explicit maintainer approval and retains the selected-component and exact runtime/profile-input handoff receipts
**Then** Story 5.7 receives the selected component for production parity and Story 3.19 receives the exact runtime/profile inputs
**And** later runtime minor changes require broker requalification and Story 4.16 append/conflict-protection re-proof.

**Given** any missing AD-26 adoption, qualification, rehearsal, PR approval or accepted input binding
**When** completion/eligibility is evaluated
**Then** Story 3.21 remains in progress and production eligibility is truthful FAIL
**And** completion never waits for already-issued Story 3.19 records, which consume these upstream inputs; their issuance and all production actions retain their separate gates.

**Approved runtime refresh (2026-11-08):** [Course correction P3](sprint-change-proposal-2026-11-08.md#p3--story-321-latest-stable-dapr-refresh) assigns the following bounded refresh; this extends the in-progress story without completing it. The native stock 1.19.1 subtle APIs returned 501, so the optional payload backend is qualified by 8.12 using supported streaming APIs. No crypto or append capability follows from a version number.

**Given** the owner-selected 1.19.1 release targets
**When** active locks, tool declarations, images, charts and fixtures are refreshed
**Then** exact source commits, release checksums, Linux amd64/arm64 image and chart identities match the downloaded artifacts, all active owners are inventoried, and previous evidence retains its original identities
**And** Builds owns shared tool/runtime pins, the .NET SDK remains at current latest stable 1.19.0, and no unrelated dependency/gitlink or Platform cluster update is included.

**Given** a runtime minor upgrade
**When** acceptance runs
**Then** affected broker, routing/app-token/access-control, actor persistence/reminder, scheduler/placement, snapshot/restore and compatibility lanes execute on the new subject
**And** a pin change or old green result passes none of those guarantees; Story 4.16 retains its required append/conflict-protection re-proof.

**Given** sealed OQ8 and original-runtime lanes
**When** current CI inputs are refreshed
**Then** their historical subjects remain intact until their exact planned reseal; a separately bound qualification lane may exercise the latest runtime independently
**And** results are not relabelled as sealed-lane equivalence or production eligibility.

**Historical reconciliation (2026-10-20):** In progress. The retained report has four rejected/unresolved broker checks and a failed latest Docker preservation capture; the current read-only verifier stops earlier on pre-existing unlisted bytecode. No broker is selected. The user approved the [shared-host course correction](sprint-change-proposal-2026-10-20.md) and [ES-DIAG intent](../implementation-artifacts/spec-3-21-local-broker-failure-diagnosis.md); current-subject corrective authorization remains a build preflight. Builds/CI development pins remain runtime `1.18.2` / CLI `1.18.0`; no protected inputs were changed.

### Story 3.22: Bounded Qualification Evidence Production And Admission

As a maintainer,
I want qualification runs to retain bounded summaries and verified external output,
So that repeatable proof does not make every source checkout grow with raw run volume.

**Requirements coverage:** Repository/release reliability under PRD §6.3 and the approved §8.1 storage constraint; supporting NFR10, NFR11 and NFR16 evidence integrity. No new runtime capability or primary functional requirement.

**Architecture constraints:** AD-11 and AD-12; existing sealed subjects and approvals keep their original identities. The 2026-10-21 storage amendment is recorded in the spine without refreshing the older `inputDocumentDigests`; Story 9.3 owns substantive planning-baseline reconciliation.

**Dependencies and ownership:** Approved [2026-10-21 Sprint Change Proposal](sprint-change-proposal-2026-10-21.md); applicable owner authorization documented in the owning spec under AD-12; coordinated Hexalith.AI.Tools `/pushall` rollout described in proposal P5. EventStore owns its producer/readers, tests, ignores and bounded guidance. Hexalith.AI.Tools owns the distributable skill selection change; do not edit or execute a skill under `references/`.

**Acceptance Criteria:**

1. A versioned producer/reader contract retains command identity, status, timing, output length/hash, representation, bounded excerpt, and artifact reference. Full output is external and written once per artifact identity. Large history inventories are external; committed preservation records use bounded inventories/digests, not repeated full captures.
2. All content-dependent witness/import/cleanup checks resolve and verify complete output through a common bounded reader before parsing. Legacy packet readers remain available for original sealed inputs. Missing, corrupt, truncated, wrong-size, wrong-attempt, substituted, or unavailable output cannot pass. Tests use small fixtures and exercise those cases.
3. New-run `.gitignore` exclusions follow the existing log/package negations so the final matching rule wins. They cover `_bmad-output/**/evidence/` archive types (`*.zip`, `*.gz`, `*.part*`), videos (`*.webm`), `trace/` and `traces/`, `commands.json`, and generated report/result trees. Run screenshots are excluded by generated-output directory; source-owned snapshot baselines remain tracked. Do not broadly ignore all JSON or all evidence.
4. A representative 5,116-command synthetic run proves the committed metadata budget and excerpt cap without live Docker/.NET probes; output volume does not create additional retained copies. Independently exercise at least one real producer/reader round trip with external output.
5. Security recognition and secret-scan regressions preserve their rejection behavior. A schema change cannot bypass source seals or adjacent-credential scanning.
6. The final result records exact verification commands and bounded outcomes. No new P1R usability, package/runtime qualification, or story-completion authority is inferred.

**Current reconciliation (2026-10-21):** Backlog. Administrator approved the complete proposal with “approve” in the course-correction conversation. Approval establishes this storage work package and its budgets; it is not a runtime qualification, evidence seal, readiness verdict or external publication authority. Story 3.23 follows consumer migration and verified artifact availability.

**Current reconciliation (2026-10-23):** Done — superseded by the [evidence-storage simplification spec](../implementation-artifacts/spec-evidence-storage-simplification.md). Evidence folders are ignored local scratch and `scripts/check-committed-files.sh` rejects committed evidence and files over 1 MiB in the pre-commit hook and CI; the bounded producer/reader contract, external output and metadata budgets above are not built.

### Story 3.23: Retire Bulky Qualification Evidence

As a maintainer,
I want bulky retained qualification output removed from the current source tree after its consumers are migrated,
So that updated checkouts shrink while historical proof and regression behavior remain verifiable.

**Requirements coverage:** PRD §8.1 evidence-storage lifecycle; supporting NFR10, NFR11 and NFR16. This is storage retirement, not consumer-runtime infrastructure removal or a change to FR36 authority.

**Architecture constraints:** AD-11 and AD-12; preserve original receipt/subject identities, secret-scan rejection behavior and OQ8 closure contracts.

**Dependencies and ownership:** Story 3.22; approved [2026-10-21 Sprint Change Proposal](sprint-change-proposal-2026-10-21.md); exact-path retirement manifest and applicable dated amendments to frozen preservation obligations. EventStore owns P1R and any selected Story 6.4 output. OQ8 `story-4-14`, `story-4-15` and successor packets are excluded from the initial set unless their migration is separately proven safe. `SecretsProtectionTests.cs`, its recognition partial, and the P1R witness/import/runtime/isolation readers are explicit consumer-inventory inputs.

**Acceptance Criteria:**

1. Create a bounded retirement manifest listing the exact paths, sizes, original hashes and commit identities, consuming readers, retained small fixtures, external artifact identities, and reason. Group repeated paths by shared artifact identity while preserving logical attempt identities and original outcomes. Keep a compact one-to-one path mapping for removed paths; externalize an oversized detailed inventory behind its own verified reference.
2. Amend preservation/frozen storage obligations through the dated owner process. Preserve original receipts and subjects; append a migration record. Do not regenerate or repin historical evidence to make it appear unchanged.
3. Upload or identify durable acceptance-relevant bytes and verify retrieval from a clean environment. Historical Git objects may be the explicitly selected source for legacy checks only when availability and verification are demonstrated; a shallow/default checkout cannot silently assume those objects exist.
4. Move content needed for ordinary unit tests into bounded offline fixtures with the same positive and hostile cases. Exact-historical-byte tests use explicit verified materialization. OQ8 directories remain outside the initial removal set unless this work proves their migration safe.
5. Remove the enumerated tracked output using `git rm` in its owning repository after dependent checks pass. Preserve any needed local diagnostic copy outside the checkout first. Do not run a blanket evidence deletion, history rewrite, object-store cleanup, or nested submodule update.
6. Re-run the affected tests and evidence validators on the post-removal candidate in a clean checkout using the approved external retrieval path. Report pre/post tracked bytes, remaining oversized files, removed duplicate checkout bytes, and unresolved consumers. Update owner-approved root-declared submodule pointers in a later owning-repository change; never sweep other workspaces recursively.

**Current reconciliation (2026-10-21):** Backlog. Approved as the second EventStore storage work package. No file deletion, fixture migration or artifact upload is claimed by this planning update. Git history remains intact; report measured current-tree savings only after the enumerated removals pass their dependent checks.

**Current reconciliation (2026-10-23):** Done — superseded by the [evidence-storage simplification spec](../implementation-artifacts/spec-evidence-storage-simplification.md), which removed all committed evidence together with the validators, seals and closure tests that only re-verified it, instead of a manifest-driven migration. Rewriting `main` history to reclaim the stored bytes is a separate, explicitly confirmed owner step.

### Story 3.24: Replace MediatR Pipeline In EventStore Server And Gateway

As a platform maintainer,
I want `MediatR` (`15.0.0`, RPL-1.5 / commercial license) removed from `Hexalith.EventStore`, `Hexalith.EventStore.Gateway`, and `Hexalith.EventStore.Server` and replaced with a lightweight EventStore-owned request pipeline,
So that EventStore's MIT-licensed release packages carry no RPL-1.5 or commercial license obligation.

**Requirements coverage:** Primary OR30; supports NFR11, NFR12; coordinated with Story 3.18 (`G-COMPAT`).

**Architecture constraints:** Preserve the exact command/query pipeline ordering (`LoggingBehavior` → `ValidationBehavior` → `AuthorizationBehavior` → `RouteCatalogEligibilityBehavior` → handler) and all structured logging, validation, authorization, and error semantics. No third-party mediator replacement with non-permissive licensing is introduced.

**Dependencies:** None to start implementation; NFR12 SemVer-major public-surface classification coordinated with Story 3.18 before release publication; optional `Hexalith.Builds` catalog cleanup if no other module depends on `MediatR`.

**Acceptance Criteria:**

**Given** `src/Hexalith.EventStore`, `src/Hexalith.EventStore.Gateway`, and `src/Hexalith.EventStore.Server`
**When** the MediatR replacement is complete
**Then** `SubmitCommand`, `SubmitQuery`, `SubmitCommandHandler`, `SubmitQueryHandler`, the four pipeline behaviors, and `CommandsController`/`QueriesController`/`ReplayController` use an EventStore-owned typed request/pipeline abstraction
**And** no `<PackageReference Include="MediatR" />` or `"LuckyPennySoftware.MediatR.License"` entry remains in EventStore source or release packages (`tools/release-packages.json`)
**And** restored `project.assets.json` for all 14 release packages contains zero `MediatR` or `MediatR.Contracts` references.

**Given** existing `Server.Tests`, `Gateway`/`EventStore` pipeline tests, and `Contracts.Tests`
**When** the Release build and suites execute
**Then** pipeline ordering, authorization short-circuiting, validation, route-catalog eligibility, and structured logging tests pass with zero warnings and zero regressions
**And** the removal of `MediatR` interfaces from public `Server` and `Gateway` types is explicitly classified under NFR12 (SemVer-major breaking change) with migration notes for Story 3.18.

**Current reconciliation (2026-11-29):** Backlog. Added by [sprint-change-proposal-2026-11-29-readiness-decisions.md](sprint-change-proposal-2026-11-29-readiness-decisions.md) per owner disposition on PRD §12 `OR30`.

## Epic 4: Operators Can Trust Command and Event Integrity

Operators can rely on stable event identity, durable idempotency admission, deterministic replay, crash recovery, and evidence-driven append behavior under concurrency and failure.

### Story 4.1: Event Identity And Duplicate Result Fidelity

As an event consumer,
I want persisted event identity and duplicate command results to be stable and complete,
So that subscribers can deduplicate reliably and retried commands receive semantically identical responses.

**Requirements coverage:** Primary FR23 and NFR7; supports NFR6.

**Architecture constraints:** AD-5 and AD-6. Aggregate-local sequence remains gapless, global position remains non-zero but may contain reservation gaps, and `AggregateActor` remains the sole durable event-mutation coordinator.

**UX coverage:** No direct UI requirement. Under AD-8, a duplicate cached command response remains command-acceptance evidence and must not be presented as projection-confirmed success.

**Dependencies:** None beyond the shipped EventStore persistence, publisher, and idempotency seams.

**Historical reconciliation:** Retained as Story 4.1 and recorded as done. The production behavior was preserved; review strengthened caller-boundary evidence. Final gates passed: focused Server 82/82, full Server 2304 passed with 25 skips, Testing 145/145, and Release build with zero warnings/errors.

**Acceptance Criteria:**

**Given** a non-empty command result reaches the production aggregate persistence path
**When** events are committed
**Then** one contiguous range is reserved through the DAPR-backed global-position actor, every event receives a unique non-zero position, and aggregate-local sequence values remain gapless and unchanged
**And** a failed aggregate commit may leave a reserved global-position gap, so strict gapless global commit order is not promised.

**Given** a persisted event is published or republished
**When** CloudEvent metadata is created
**Then** `cloudevent.id` equals the persisted envelope `MessageId` and remains stable for the same event
**And** distinct events, including events from different aggregates with equal correlation and local sequence, retain distinct IDs.

**Given** corrected idempotency state resolves a command as a duplicate
**When** the cached result is returned through the actor boundary
**Then** `Accepted`, `ErrorMessage`, `CorrelationId`, `EventCount`, `ResultPayload`, `BackpressureExceeded`, `BackpressurePendingCount`, and `BackpressureThreshold` exactly match the stored original for accepted and rejected outcomes
**And** additive compatibility defaults are retained for older records that never stored a newer field.

**Given** normal EventStore server composition is inspected
**When** allocator and actor registrations execute
**Then** `IGlobalPositionAllocator` resolves to the DAPR actor-backed implementation, `GlobalPositionActor` is registered, committed allocator state advances, and testing fakes emit non-zero positions
**And** the zero-producing no-op allocator remains only a direct-test/compatibility fallback and cannot satisfy production evidence.

**Given** Story 4.1 validation runs
**When** focused allocator, persistence, publisher, subscriber-idempotency, duplicate-result, registration, full Server, Testing, and Release-build gates execute
**Then** persisted positions, stable message identity, all eight duplicate-result fields, and production wiring pass through observable state and caller behavior
**And** no idempotency re-keying, global-position sharding, projection semantics, publication recovery, package, topology, or public-contract change is introduced.

### Story 4.2: Resume And Idempotency Integrity

As an operator,
I want command pipeline resume and idempotency checks to match the exact command being processed,
So that stale pipeline state cannot hijack another command or prevent a valid retry.

**Requirements coverage:** Primary FR27 and NFR7; supports NFR16 through persisted production-path evidence.

**Architecture constraints:** AD-5, AD-6, AD-10, and AD-12. Exact command identity is `(MessageId, normalized CausationId, CommandType)`; correlation is tenant-scoped tracing/grouping metadata, never primary command identity.

**UX coverage:** No direct UI change. Any touched operator copy identifies the value as a message/status key, reports ambiguity safely, and never turns command acceptance into projection-confirmed success.

**Dependencies:** Completed Story 4.1 stable event identity and duplicate-result fidelity; publication recovery remains owned by Story 4.4.

**Historical reconciliation:** Retained as Story 4.2 and recorded as done. Final deterministic gates included Server 2339 passed with 25 skips, Client 637/637, REST generators 124/124, Testing 150/150, Admin Server 717 passed with 18 skips, LiveSidecar 29/29, focused integration 50/50, and a zero-warning/error Release build. Two unchanged root-guidance policy failures and the nonterminating broad live-routing lane were recorded separately rather than reported as passes.

**Acceptance Criteria:**

**Given** a pipeline checkpoint exists under a reused correlation ID
**When** an incoming command is considered for resume
**Then** normalized `MessageId`, `CausationId`, and `CommandType` must all match ordinally before any persisted stage resumes
**And** a mismatched pre-commit checkpoint is safely drained/ignored, while committed or unverifiable legacy state is preserved or handed to its original message-keyed recovery path without executing under the new identity.

**Given** command state may exist for an aggregate
**When** the incoming tenant does not match the actor tenant
**Then** typed tenant validation completes before any idempotency, pipeline, pending-count, event, snapshot, metadata, status, archive, correlation-index, or drain read/write
**And** the support-safe denial performs zero state mutation and reveals no cross-tenant command existence.

**Given** the same exact command is retried
**When** its prior outcome is classified
**Then** pre-commit transient infrastructure or exhausted persistence-conflict outcomes remain retryable, while accepted, no-op, and domain-rejected outcomes return the original eight-field result
**And** stored-but-unpublished events remain non-reexecuting recovery work on Story 4.4's drain path.

**Given** a message-keyed idempotency record is found
**When** its stored causation or command type differs, its identity is incomplete, or bounded legacy lookup cannot prove the exact tuple
**Then** processing fails closed with non-retryable support-safe `command_identity_conflict`
**And** no cached result from another command is returned and no pipeline, idempotency, status, archive, drain, or event evidence is deleted or overwritten.

**Given** terminal idempotency state is retained
**When** application-level expiry is evaluated
**Then** centrally validated retention defaults to 24 hours and cannot be shorter than status/archive retention, deterministic expiry uses the configured time source, and only an exact safe identity may expire or migrate
**And** actor-state TTL caching, missing legacy expiry, or an unavailable/corrupt record never silently becomes a fresh miss.

**Given** status and archive records are written or queried
**When** their primary keys and compatibility index are evaluated
**Then** authoritative keys use `{tenant}:{messageId}` plus the existing type suffix, records remain self-describing, and a bounded tenant-scoped one-to-many correlation index uses entry expiry, ETag concurrency, and deterministic retry/overflow behavior
**And** ambiguity directs the caller to `MessageId`, index failure never invalidates message-primary lookup, and no state-store scan or cross-tenant lookup is introduced.

**Given** command identity crosses gateway, replay, generated REST, client, error, or Admin seams
**When** tracking responses and routes are produced
**Then** message/status identity remains distinct from correlation metadata, absolute gateway-owned `Location` uses the message key when configured, replay generates a new ULID-safe `MessageId`, and identity conflicts return support-safe HTTP `409` without `Retry-After`
**And** generated external APIs remain gateway delegators and correlation compatibility never selects an arbitrary message.

**Given** Story 4.2 validation runs
**When** actor, state-machine, security, idempotency, store/fake, gateway, generator, replay, Admin, and higher-tier lanes execute
**Then** tests inspect committed tenant/message-keyed state, exact resume, drain handoff, retry outcomes, correlation-index state, and absence of unauthorized reads
**And** HTTP status or mock-call evidence alone is insufficient, duplicate-result fidelity and stable event IDs remain intact, and broad environment blockers are reported without weakening the deterministic gates.

### Story 4.3: Deterministic Replay Dispatch And Serialization

As a domain maintainer,
I want event replay and projection dispatch to resolve event types deterministically,
So that rehydration cannot apply the wrong event or silently bind an empty payload.

**Requirements coverage:** Primary FR29; supports NFR6.

**Architecture constraints:** AD-5 and AD-6 plus the architecture stack rule that command, rehydrate, project, and pub/sub payload readers share one platform serialization path. Persisted and wire bytes are unchanged by this readers-only correction.

**UX coverage:** No direct UI requirement; ambiguity is surfaced as a typed, support-safe diagnostic containing type identity only, never payload content.

**Dependencies:** Stable persisted event type/identity from Story 4.1; no dependency on later recovery or OQ8 work.

**Historical reconciliation:** Retained as Story 4.3 and recorded as done. The frozen readers-only spec was implemented by `37fdcd1f` with replay ambiguity context completed by `3eb561c8`; deferred writer unification and typed-event silent-drop work remain outside this story.

**Acceptance Criteria:**

**Given** apply methods are discovered for aggregate rehydrate or projection replay
**When** the dispatch table is built
**Then** one shared resolver registers each supported event type by exact full name and compatible short name while rejecting duplicate candidate ownership deterministically
**And** generic-definition and by-reference `Apply` overloads cannot become dispatch candidates.

**Given** a stored event type name is resolved
**When** exact and compatibility matching execute
**Then** resolution order is exact full name, exact short name, then the unique longest suffix anchored by `.` or `+`, after stripping assembly qualification
**And** unordered dictionary enumeration, unanchored suffix coincidence, or a shorter competing suffix can never choose the handler.

**Given** two or more candidates survive the winning exact or anchored key
**When** resolution runs
**Then** a byte-stable `AmbiguousApplyMethodException` names the stored event type and ordinally sorted candidate type names
**And** replay converts that ambiguity to its existing categorized failure contract rather than silently choosing a method or returning an unclassified server error.

**Given** legacy short names, nested CLR names, assembly-qualified names, suffix collisions, near-misses, and equal-name candidates are exercised
**When** both rehydrate and projection paths run
**Then** unambiguous compatibility cases resolve correctly, near-misses retain each path's existing not-found behavior, and all ambiguity cases fail consistently
**And** the pre-existing boundary-valid suffix tests remain unchanged and passing.

**Given** command or event payload JSON uses camelCase or historical PascalCase property names
**When** command, rehydrate, project, or pub/sub readers deserialize it
**Then** every reader uses the immutable shared `EventStorePayloadSerialization.Options` with case-insensitive binding and populates all properties
**And** no path silently returns a default-constructed payload because of casing drift.

**Given** this readers-only change is inspected
**When** source and regression guardrails run
**Then** exactly one event-type suffix resolver remains, every covered reader explicitly uses the shared options object, and deliberate anchor/options mutations make the guardrails fail
**And** `EventPersister`, `DomainServiceWireResult`, `FakeEventPersister`, payload-protection metadata, query cursors, Admin JSON, DAPR serializer options, persisted bytes, and wire bytes are unchanged.

### Story 4.4: Committed Event Publication Recovery

As an operator,
I want the system to recover events committed but not published,
So that a crash after persistence cannot permanently strand subscriber delivery.

**Requirements coverage:** Primary FR30 and NFR7; supports NFR16.

**Architecture constraints:** AD-5, AD-6, and AD-12. Recovery preserves `AggregateActor` mutation ownership, reuses stable persisted `MessageId` values, and proves durable state rather than only calls or responses.

**UX coverage:** No direct UI implementation. Command-status responses expose additive, support-safe recovery reason and tri-state retryability so later operator surfaces can distinguish armed recovery, terminal failure, and legacy unknown state honestly.

**Dependencies:** Completed Stories 4.1 and 4.2 provide stable publication identity, exact message-keyed recovery state, and recoverable idempotency classification.

**Historical reconciliation:** Retained as Story 4.4 and recorded as done. Recovery landed through `0776785f`, `86308550`, and follow-up `4b0a7b1d`; cross-aggregate sweeping and append fencing remain outside this story.

**Acceptance Criteria:**

**Given** events and an `EventsStored` checkpoint are staged for commit
**When** the actor-owned state batch is saved
**Then** a minimal deduplicated message/correlation entry in one fixed-name unpublished-publication index becomes durable in the same batch without another round trip
**And** capacity is checked before event commit so a new range is never deliberately committed without discoverable recovery evidence.

**Given** the process crashes after event commit but before a drain record exists
**When** that aggregate actor activates
**Then** activation reads the one known index key, reconstructs the drain from the complete stored sequence range, and registers its reminder without requiring command resubmission
**And** missing or incomplete source state is pruned or diagnosed without fabricating an event range.

**Given** a drain record committed but its reminder was lost
**When** actor activation processes the index entry
**Then** it re-registers the reminder without changing the retry count
**And** registration failure leaves durable state intact for another activation.

**Given** activation encounters multiple or malformed entries
**When** recovery work is evaluated
**Then** work is bounded per activation, dead entries are pruned, the whole hook catches failures and degrades safely, and later entries cannot starve permanently
**And** activation never publishes, calls another actor, scans actor state, or performs unbounded I/O.

**Given** a drain reminder republishes the persisted range
**When** publication succeeds or repeats
**Then** the complete range is sent with each CloudEvent ID equal to the persisted event `MessageId`, allowing subscriber deduplication, and terminal cleanup removes the drain/index state and balances pending count
**And** the recoverable idempotency record transitions to `Terminal` so normal retention resumes.

**Given** drain publication fails
**When** attempts remain below the configured default bound of eight
**Then** the incremented retry state remains durable, the reminder continues, and status reports `Retryable: true` with a bounded reason
**And** environment/product failure classification and support-safe telemetry retain the message identity without payload disclosure.

**Given** the bounded attempt count is exhausted
**When** dead-letter publication succeeds
**Then** the range is durably marked dead-lettered once before drain/index/reminder removal, pending count is decremented exactly once, idempotency becomes terminal, and status reports non-retryable `drain_attempts_exhausted`
**And** if the dead-letter sink fails, the record, index, reminder, and events remain for a later attempt rather than being dropped.

**Given** older command-status records are read
**When** recovery fields are absent
**Then** trailing optional fields deserialize compatibly and `Retryable: null` means legacy unknown, never permanent failure
**And** no `CommandStatus` enum member, integer value, terminal classification, `EventPublisher` retry loop, global sweep, or global-position behavior changes.

**Given** Story 4.4 validation runs
**When** crash-window, activation, per-creation-site index, capacity, stable-ID, success, bounded-failure, exhaustion, dead-letter-failure, retention-transition, response-mapping, and mutation tests execute
**Then** each guard is proven by a named failing mutation and persisted actor end state
**And** `EventPublisher.cs` and `CommandStatus.cs` remain unchanged while Server, Contracts, Client, and Release gates pass under their normal per-project workflow.

### Story 4.5: Append Durability Race Evidence

As an architect,
I want real DAPR conflict behavior proven before changing append fencing,
So that provider-portable concurrency design is based on observed production-path semantics rather than assumptions.

**Requirements coverage:** Primary FR31 and NFR7; supports NFR16.

**Architecture constraints:** AD-5 and AD-12. Actor-only append ownership remains required, but physical write-once enforcement is explicitly unproven until a separately approved provider-portable fence passes production-path evidence.

**UX coverage:** No direct UI implementation. Any exposed conflict or blocker remains a bounded support-safe classification and never claims that an accepted actor response proves durable write-once behavior.

**Dependencies:** Completed Stories 4.1 and 4.4 provide stable event identity, production allocator behavior, and recovery seams; the live evidence lane remains outside deterministic release gates.

**Current reconciliation (2026-11-21).** The August 26 review accepted the FR31 race observation for Dapr 1.18.1 and Redis 6. The raw second write became durable and the accepted actor write silently replaced it. The current evidence work is `in-progress` under OR15. The spec records source drift and unresolved runtime attribution. Re-run the live-sidecar lane with attributable runtime, provider and source identities and record the result in the owning spec under AD-12. Story 4.16 owns the separate conflict-prevention proof for G-APPEND.

**Acceptance Criteria:**

**Given** two independently identified writers target the same aggregate event/metadata keys
**When** the live-sidecar race holds the production actor path immediately before persistence and performs the competing raw actor-state transaction
**Then** both writer identities, gate timing, raw response, allocator attempts, exceptions, intermediate durable store reads, final events, and metadata sequence are captured without relying on HTTP status alone
**And** the actor-dispatched serialization control remains separate from the unsupported second-writer race.

**Given** the captured race reaches quiescence
**When** the outcome classifier evaluates the exact retained values
**Then** the stream is classified deterministically as gapless/duplicate-free serialization, recognized writer rejection, retry, overwrite/loss, corruption, empty state, or environment/probe failure
**And** every final event must match one of the two contender identities, sequence bounds are checked before enumeration, and infrastructure failure cannot masquerade as a conflict result.

**Given** the provider supports generic-state ETags
**When** a known-current token is used, then made stale by an intervening update
**Then** the first conditional write and direct Redis readback prove the accepted value, while the stale write returns the observed DAPR conflict status/code and is not persisted
**And** that control is explicitly not treated as proof that actor-state transactions supply or enforce the same token.

**Given** the aggregate append path contains conflict catches and a configured retry budget
**When** the race evidence is reviewed
**Then** each catch/retry surface is classified as observed, not reached, not exercised, or inconclusive with exact source and runtime evidence
**And** one negative provider run cannot label a path dead for other providers or justify changing catches, retries, ETags, or metadata.

**Given** live evidence is captured
**When** its support-safe packet is sealed
**Then** exact rerun commands, provider and DAPR identities, raw captures, deterministic classifier/parser results, source hashes, redaction checks, timestamps, limitations, and a complete evidence manifest validate from current tracked bytes
**And** CI or a blocking repository test executes that validator so later source/evidence drift cannot remain green.

**Given** the current packet fails source binding or runtime attribution
**When** Story 4.5 status is evaluated
**Then** it remains in progress with the exact mismatch, live-environment blocker, consequence, and rerun trigger recorded
**And** the earlier observation remains historical evidence but cannot be presented as a currently validated completion packet.

**Given** a conforming multi-profile packet is available
**When** architecture selects add/change/defer for append fencing
**Then** the decision names supported provider profiles, the provider-portable ETag/first-write or equivalent invariant, an accountable owner, activation trigger, and separately approved implementation/evidence story
**And** Story 4.5 changes no production persistence, ETag, retry, global-position, release-workflow, or test-category behavior and grants no authority to implement the fence.

**Given** the live lane is classified in CI
**When** required infrastructure is unavailable or behavior is product-invalid
**Then** environment blockers and product/evidence failures remain distinct, the test stays outside the deterministic release gate, and neither outcome is silently skipped or called passed
**And** no later story retroactively makes this story's unsafe or incomplete result executable.

### Story 4.6: Global Position Sharding Spec Renegotiation

As a platform architect,
I want the global-position allocation strategy renegotiated and specified before sharding,
So that ordering metadata can scale without silently violating the frozen global-ordering contract.

**Requirements coverage:** Primary FR24; supports NFR6 and NFR7.

**Architecture constraints:** AD-6 and AD-13. The current allocator remains authoritative until a human-approved replacement specification defines the exact shard boundary, ordering meaning, and migration contract.

**UX coverage:** No direct UI implementation. Any future operator surface must label shard-local versus globally comparable positions accurately and must not imply ordering guarantees the approved spec does not provide.

**Dependencies:** Completed Story 4.1 establishes the current non-zero, unique, gappy global-position and stable MessageId contracts. Story 4.5 becomes a prerequisite only if the selected design also changes append fencing or provider write semantics.

**Current reconciliation (2026-11-29):** Done for planning-only specification renegotiation ([sprint-change-proposal-2026-11-29-readiness-decisions.md](sprint-change-proposal-2026-11-29-readiness-decisions.md)). `spec-4-6-global-position-sharding-spec-renegotiation-2.md` records `jpiquot`'s `2026-10-31` planning approval of `spec-dapr-global-event-ordering-v2.md` (normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`) and passing local mechanics (`34/34`). Frozen `spec-dapr-global-event-ordering.md` (v1 single global allocator) remains the sole runtime authority; Section 7 empirical production-provider qualification and v2 sharded-allocator runtime implementation are explicitly deferred post-MVP per PRD §9.2 and require a separate implementation story.

**Acceptance Criteria:**

**Given** the approved global-ordering spec is frozen
**When** a sharded allocator is proposed
**Then** the required human renegotiation path records the exact old clauses being retained, amended, or superseded and produces a content-bound approved successor specification
**And** no source, persisted-state, public-contract, migration, or topology change starts before that approval.

**Given** tenant-scoped, domain-scoped, and any composite/hierarchical option are compared
**When** the architecture decision is made
**Then** each option documents allocation ownership, contention reduction, position uniqueness, monotonicity boundary, gap behavior, commit-order limitations, hot-shard behavior, failure recovery, scaling characteristics, and provider dependencies
**And** the selection names measurable reasons and rejected alternatives rather than assuming that a narrower actor ID is sufficient.

**Given** positions may no longer be totally comparable across shards
**When** the public and persisted ordering contract is specified
**Then** the representation, shard identity, equality/uniqueness rules, comparison rules, cursor/checkpoint semantics, projection/rebuild behavior, diagnostics, and unsupported comparisons are explicit
**And** consumers cannot accidentally sort shard-local scalar values as a trustworthy global order.

**Given** existing events and allocator state predate sharding
**When** migration and rollout are designed
**Then** the spec defines discovery, versioning, mixed-history reads, initialization, collision avoidance, cutover/rollback, partial deployment, downgrade behavior, and evidence needed to prove no identity reuse or sequence regression
**And** historical global positions remain immutable and interpretable under a documented compatibility rule.

**Given** later implementation changes allocation
**When** its focused and production-path tests execute
**Then** per-aggregate sequence remains gapless, event `MessageId` and CloudEvent ID remain stable, and positions are non-zero, unique, and monotonic within the approved shard boundary
**And** multi-host, restart/failover, mixed-version, migration, overflow, and failure tests prove the exact approved semantics through persisted state rather than mocks alone.

**Given** Story 4.6 completion is requested
**When** the specification packet is reviewed
**Then** the selected strategy, versioned schema/API impact, consumer guidance, rollout/rollback plan, evidence matrix, accountable owners, and approvals are complete and content-bound
**And** completion authorizes only downstream planning under that spec, not implementation, deployment, or migration by itself.

### Story 4.7: Tenants Query Provenance Follow-Up

As a platform maintainer coordinating with Tenants maintainers,
I want Tenants producer-side freshness aliases removed or explicitly classified as non-projection-backed,
So that Tenants never presents an opaque ETag as projection version or authoritative current/stale evidence.

**Requirements coverage:** Supports primary FR15, NFR8, and NFR16; owns no EventStore platform prerequisite or final FR15 closure.

**Architecture constraints:** AD-14 and AD-15. Genuine lifecycle/version evidence is authoritative only for `ProjectionBacked` routes; `HandlerComputed` and `Unknown` routes cannot synthesize it from ETag.

**UX coverage:** Supports UX-DR20, UX-DR21, UX-DR25–UX-DR27, UX-DR38, and UX-DR40 by ensuring affected Tenants UI/API consumers render `Unknown`, omit unsupported lifecycle/version claims, and keep ETags opaque until genuine projection evidence exists.

**Dependencies:** Completed Story 1.2 owns EventStore route provenance enforcement, and completed Story 2.11 owns generated REST/Tenants consumption. Neither depends on this external follow-up.

**Authority and status:** Story 4.7 remains backlog. Any Tenants source, test, documentation, commit, branch, pull-request, or gitlink mutation requires separately authenticated Tenants-maintainer authority; planning approval does not grant it.

**Acceptance Criteria:**

**Given** the exact authorized Tenants baseline is inspected
**When** query producers and routes are inventoried
**Then** every place that aliases `ProjectionVersion` or lifecycle freshness from ETag, timestamp, or another non-persisted surrogate is recorded with route provenance and consumer impact
**And** the inventory is complete for generated API, typed client, UI, package/source modes, and relevant producer tests before edits begin.

**Given** an affected route has genuine projection-backed read-model evidence
**When** its producer response is corrected
**Then** `ProjectionVersion`, freshness/lifecycle state, degraded/warning state, paging evidence, and ETag flow through the canonical platform metadata contract from persisted production-path evidence
**And** ETag remains an opaque HTTP validator rather than a parsed or displayed projection version.

**Given** an affected route is handler-computed or cannot prove persisted projection provenance
**When** its route classification and metadata are emitted
**Then** it is explicitly `HandlerComputed` or `Unknown`, authoritative lifecycle/version fields are absent, and consumers render `Unknown`
**And** the producer cannot fabricate `Current`, `Stale`, `Rebuilding`, `Degraded`, or `Unavailable` from response age or ETag.

**Given** Tenants maintainer approval is unavailable or the producer fix is incomplete
**When** EventStore and existing consumers run
**Then** Story 1.2's route classification blocks fabricated lifecycle claims and Story 2.11's generated/API/UI consumers omit or render unknown evidence safely
**And** Story 4.7 remains visible without reopening or blocking those completed EventStore-owned stories.

**Given** the Tenants change is validated
**When** focused and higher-tier lanes run in each applicable source/package mode
**Then** producer metadata, gateway propagation, generated headers, typed-client mapping, and UI presentation agree with route provenance and inspect persisted read-model state for projection-backed cases
**And** compilation, mock metadata, HTTP success, or an ETag alone cannot satisfy NFR16.

**Given** Story 4.7 completion is requested
**When** authority and runtime identity are reviewed
**Then** evidence names the authenticated Tenants maintainer approval, approved PR/commit, exact Tenants SHA, accepted scope, source/package mode, command results, and production-path proof
**And** without that exact evidence the story remains backlog or review; no EventStore gitlink movement, producer-fix claim, or external completion is inferred.

### Story 4.8: Durable Admission Evidence Ledger

**Classification:** Historical planning and implementation-evidence ledger; non-executable and intentionally exempt from a user-story/BDD implementation body.

**Historical requirements coverage:** FR27, NFR7, and NFR16. Closure authority is delegated exclusively to executable Stories 4.9–4.15.

**Architecture authority:** AD-5, AD-10, AD-12, and AD-25 under the approved 2026-07-20 OQ8 proposal and Architecture + Security + Test-approved OQ8 design version 1.0.0, SHA-256 `1a55b0302e91233e12db91e6e245f0a22d6bf13fcf6cdf5ee0cbe5759f08dcd8`.

**UX coverage:** None directly. Public/support-safe errors and later operator evidence are owned by the applicable child stories; this ledger renders no capability or UI state.

Story 4.8 preserves the original umbrella acceptance boundary, task history, source-candidate evidence, unresolved findings, and authority chain at `_bmad-output/implementation-artifacts/4-8-durable-tenant-scoped-idempotency-admission-and-expired-key-precedence.md`. It has no sprint execution status and must never be classified `ready-for-dev`, `in-progress`, `review`, or `done`.

**Child mapping:**

- Former Tasks 2–3 map to Story 4.9, Trusted Admission Contract And Protected Identity.
- Former Task 4 maps to Story 4.10, Digest Directory Rotation And Key Retirement.
- Former Task 5 and the non-expiry replay/reconciliation portion of Task 6 map to Story 4.11, Admission State Machine And Current-Fence Enforcement.
- The expiry/public-response portion of Task 6 and compaction/deletion/legal-hold portion of Task 7 map to Story 4.12, Expiry Compaction And Tombstone Retention.
- The legacy inventory/migration portion of Task 7 maps to Story 4.13, Legacy Admission Migration And Fail-Closed Reconciliation.
- Former Task 8 implementation evidence and packet production map to Story 4.14, OQ8 Multi-Host Production Evidence.
- Former Task 8 review/release handoff and final documentation reconciliation map to Story 4.15, OQ8 Platform Closure And Handoff.

**Ledger preservation rules:**

- Former Task 1 remains shared planning history and Task 9 documentation follows the child that owns each behavior.
- Checked boxes and candidate commit `4fd0c34ff24c26dd6435f341eebe969a09bfc929` are historical evidence only; no child inherits `done`, approval, review acceptance, release identity, or external authorization from this ledger.
- Stories 4.9–4.15 form the backward-only sequence `4.9 → 4.10 → 4.11 → 4.12 → 4.13 → 4.14 → 4.15`; only independently accepted child evidence advances the chain.
- Only Story 4.15 may close the EventStore OQ8 platform gate. Folders retains ownership of its canonical OQ8 evidence and final cross-repository closure.
- Any ledger/source-candidate conflict is resolved from the current PRD, architecture, approved OQ8 authority, and child artifact—not by reopening or executing Story 4.8.

### Story 4.9: Trusted Admission Contract And Protected Identity

As a platform security maintainer,
I want admission identity derived only from trusted canonical intent and an opaque caller key,
So that public input cannot choose execution authority or leak protected material.

**Requirements coverage:** Primary ownership of the trusted-admission and protected-identity slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-3, AD-5, AD-10, AD-12, and AD-25 under OQ8 design digest `1a55b0302e91233e12db91e6e245f0a22d6bf13fcf6cdf5ee0cbe5759f08dcd8`.

**UX coverage:** No direct UI implementation. Public validation and conflict responses remain typed and support-safe; opaque keys, canonical intent, digests, stored identity, and authorization facts are never rendered or disclosed.

**Dependencies:** Approved OQ8 design and non-executable Story 4.8 ledger; first executable story in the strict 4.9–4.15 chain.

**Historical reconciliation:** Retained as Story 4.9 and recorded as done only after focused child review. Review patches closed mutable adapter metadata, public-controller propagation, target-binding, canonical-size, eager-registration, and exact multibyte-boundary gaps; 69 focused tests and the complete Server suite passed with 2,881 passes and 25 skips.

**Acceptance Criteria:**

**Given** authentication, current operation/tenant authorization, payload validation, and canonical domain validation succeed
**When** idempotency admission begins
**Then** exactly one registered server-trusted adapter supplies a versioned canonical-intent descriptor and fixed retention class from eagerly validated immutable metadata
**And** public JSON, headers, extensions, or callers cannot select or override adapter, operation, descriptor version, canonical bytes, policy, tier, digest, partition, actor, fence, state, or expiry authority.

**Given** adapter-controlled intent is encoded
**When** operation, canonical target, semantic payload/options, policy version, delegated task scope, and behavior-affecting credential scope are serialized
**Then** encoding is versioned, length-prefixed, type-tagged, ordinal, duplicate-property rejecting, schema-normalized, and bounded both per field and as a complete byte sequence
**And** transport correlation, bearer/provider tokens, clocks, traces, delivery attempts, retry metadata, and other non-semantic values cannot change intent identity.

**Given** a caller supplies an opaque idempotency key
**When** request validation and gateway mediation run
**Then** the unchanged key reaches only the trusted admission boundary, accepts/rejects exact UTF-8 byte bounds including the 4,096-byte limit, and remains distinct from ULID-safe `MessageId`, aggregate identity, correlation, and causation
**And** no generated downstream identity or public descriptor substitutes for it.

**Given** admission identity is derived
**When** tenant, key, collision, and canonical-intent material are processed
**Then** versioned domain-separated HMAC-SHA-256 derivations produce the tenant/key partition digest, collision-verification tag, and protected intent digest using the approved key version
**And** comparisons are constant-time and temporary secret/plaintext buffers are zeroed when no longer required.

**Given** one tenant reuses a raw key across another operation, aggregate, target, delegated scope, or behavior-affecting credential scope
**When** the trusted descriptors are compared
**Then** the protected actor identity still finds the same tenant/key authority and the changed intent produces a conflict rather than fresh execution
**And** the same raw key in another managed tenant remains cryptographically and durably isolated.

**Given** protected values pass through persistence and diagnostics
**When** state, status, archives, indexes, downstream envelopes, logs, traces, metrics, exceptions, Problem Details, and evidence are scanned using real sentinel keys and intent values
**Then** raw keys and canonical intent appear nowhere outside the bounded trusted processing boundary
**And** tests injecting only precomputed digests cannot satisfy the no-leak proof.

**Given** any adapter, operation, descriptor version, policy, key material, canonical input, authorization, or configuration is unknown, invalid, unavailable, oversized, or mutable
**When** admission is requested
**Then** it fails closed before admission-state access or downstream execution with a stable support-safe outcome
**And** no key is consumed, authority inferred, or protected detail disclosed.

### Story 4.10: Digest Directory Rotation And Key Retirement

As a platform security maintainer,
I want one versioned digest directory to govern key rotation and retirement,
So that rotation cannot create multiple admission authorities or expose caller keys.

**Requirements coverage:** Primary ownership of the digest-key rotation, collision, directory, and retirement slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-10, AD-12, and AD-25 under the approved OQ8 design. Changing digest-key version changes actor identity, so directory mediation—not per-actor serialization alone—must preserve one authority.

**UX coverage:** No direct UI implementation. Key availability, collision, promotion, and retirement failures expose only stable support-safe codes and logical version/generation metadata, never key material or protected intent.

**Dependencies:** Completed Story 4.9 trusted descriptor and protected identity boundary.

**Historical reconciliation:** Retained as Story 4.10 and recorded as done only after focused child acceptance. The original ledger's 24/24 evidence was reviewed with the versioned key ring, reader-first directory, crash-resumable promotion/redirect, dedicated collision decision, and reference-gated retirement as one unit.

**Acceptance Criteria:**

**Given** the digest-key provider starts
**When** configuration and secret material are resolved
**Then** exactly one active writer version and an ordered set of retained reader versions are validated through an injectable generation-bound key ring
**And** missing, duplicate, invalid, active-as-retired, unavailable, or unsupported versions fail readiness without exposing configuration secrets.

**Given** a trusted opaque key is presented
**When** protected aliases are derived
**Then** domain-separated HMAC-SHA-256 produces active and retained-reader tenant/key aliases with collision-verification tags, constant-time comparison, and buffer zeroing
**And** all retained reader identities are consulted through the tenant directory before any fresh active-version authority can be created.

**Given** no directory mapping exists for any safe retained alias
**When** a new admission identity is created
**Then** the directory atomically chooses one canonical active-version actor and records the aliases required for later lookup
**And** concurrent hosts cannot create independent old/new authorities for the same tenant/raw key.

**Given** an existing record must move to a new digest-key version
**When** promotion executes
**Then** the persisted, idempotent phases are prepare target, copy with exact protected state, target acknowledgement while non-executable, durable source redirect, atomic directory flip, and target activation
**And** the prior canonical actor remains authoritative until the flip, while a crash at any phase resumes or rolls back to exactly one safe authority.

**Given** active and retained key versions are served during a rolling deployment
**When** a host lacks compatible directory routing or observes incomplete promotion
**Then** readiness or admission fails closed rather than allowing split authority, a fresh miss, or execution through an unacknowledged target
**And** no version inference from process age, deployment order, or active-key preference bypasses directory state.

**Given** a partition digest matches but its verification tag does not
**When** directory or admission state is evaluated
**Then** a dedicated collision/corrupt outcome is returned before intent comparison or execution
**And** it cannot degrade to conflict, missing, migration, retry, or fresh authority creation.

**Given** digest-key retirement is requested
**When** references are inventoried
**Then** retirement is refused while the version is active or referenced by any live admission record, tombstone, directory alias, promotion, legacy-migration entry, tenant-deletion lifecycle, or legal hold
**And** it succeeds only after all authoritative references are durably absent and independently verified.

**Given** rotation/retirement evidence is reviewed
**When** current/previous versions, concurrent directory selection, interrupted promotion at every phase, collision, unavailable key, mixed-host incompatibility, refusal, later retirement, and leakage fixtures run
**Then** persisted directory/actor before-and-after state and bounded outcomes match the approved protocol
**And** raw keys, key bytes, and protected intent appear in no state, log, trace, metric, error, or evidence artifact.

### Story 4.11: Admission State Machine And Current-Fence Enforcement

As a platform operator,
I want one durable admission state machine and one current fence,
So that retries, recovery, and concurrent hosts cannot duplicate protected side effects.

**Requirements coverage:** Primary ownership of the non-expiry state-machine, exact replay/recovery, and current-fence slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-3, AD-5, AD-10, AD-12, and AD-25. The current fence is an internal admission capability, not a claim of provider-level append fencing or physical write-once storage.

**UX coverage:** No direct UI implementation. Pending, replay, conflict, recovery, unknown, corrupt, and unavailable results use stable typed support-safe semantics so consumers can present honest retry/permanence state without protected identity details.

**Dependencies:** Completed Story 4.10 directory/rotation authority and all earlier 4.9 evidence.

**Historical reconciliation:** Retained as Story 4.11 and recorded as done under its focused frozen specification. Completion belongs to its independently reviewed state/fence evidence; no unchecked Story 4.8 task or later multi-host evidence was inherited.

**Acceptance Criteria:**

**Given** no protected admission exists
**When** the trusted coordinator first grants execution authority
**Then** actor-serialized durable state atomically reserves one stable execution identity and a positive monotonic current fence
**And** state-store failure returns unavailable with no assumed reservation or downstream work.

**Given** a signed internal execution context crosses an EventStore boundary
**When** it is validated
**Then** its tenant, domain, aggregate, command, message, correlation, digest-key version, proof, and positive fence exactly match current admission state
**And** a zero, stale, missing, forged, tampered, expired, or identity-mismatched capability fails before aggregate, domain-service, provider, repository, projection, audit, scheduling, snapshot, persistence, or commit work.

**Given** a reservation is `Reserved`, `Pending`, `Recoverable`, `UnknownProviderOutcome`, `Terminal`, or `Expired`
**When** the explicit transition matrix receives a begin, resume, reconcile, complete, or invalid request
**Then** only the approved state/outcome transitions persist and every illegal transition leaves durable state unchanged
**And** unknown schema, corrupt, unavailable, ambiguous, or contradictory state never becomes missing or fresh work.

**Given** the same live intent is presented before expiry
**When** its state is pending, terminal, or conflicting
**Then** current authorization is re-evaluated without mutation on denial, equivalent terminal state replays the exact logical result, equivalent pending state returns bounded poll/retry semantics, and different intent returns permanent conflict
**And** every non-execute disposition performs zero aggregate, advisory-store, domain, provider, repository, projection, audit, or scheduling work.

**Given** a transient interruption occurs before any protected effect
**When** recovery classification is persisted
**Then** the admission becomes `Recoverable` with its stable execution identity, exact checkpoint, and existing current fence, and a safe resume reuses them without issuing another live fence
**And** no new command identity or unbounded actor-to-actor turn is manufactured.

**Given** a failure occurs after a protected effect may have happened but the result cannot be proven
**When** the state machine classifies the outcome
**Then** it becomes `UnknownProviderOutcome` and permits read-only reconciliation only
**And** uncertainty remains bounded/retryable but can never execute the mutation again as fresh work.

**Given** execution or reconciliation reaches a deterministic result
**When** terminal completion is attempted
**Then** the current capability is revalidated immediately before finalization and the exact original logical success or deterministic failure is persisted for replay
**And** stale capability, concurrent state change, or partial evidence fails closed without overwriting the current authority.

**Given** Story 4.11 validation runs
**When** exhaustive transition-table, restart/resume, replay/conflict, recovery/unknown, stale/tampered fence, repeated-boundary, exact-result, authorization-denial, zero-downstream-work, and deliberate mutation fixtures execute
**Then** persisted actor state and caller outcomes prove every named invariant with no raw-key/canonical-intent leakage
**And** this story claims no multi-host production closure, expiry/compaction, legacy migration, provider-specific fence, or OQ8 platform availability.

### Story 4.12: Expiry Compaction And Tombstone Retention

As a platform operator,
I want expired admissions compacted to durable non-executable evidence,
So that old-key reuse never becomes fresh work as replay payloads age out.

**Requirements coverage:** Primary ownership of the expiry, compaction, tenant-lifecycle, legal-hold, and tombstone-retention slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-10, AD-12, and AD-25. Expiry is inclusive and authoritative; the approved tombstone is metadata-minimized and deliberately contains no fence.

**UX coverage:** No UI implementation. The public contract is a stable indistinguishable non-retryable `idempotency_key_expired` response with refresh-and-new-key guidance, no `Retry-After`, and no protected intent/tier/history disclosure.

**Dependencies:** Completed Story 4.11 state-machine and current-fence enforcement.

**Historical reconciliation:** Retained as Story 4.12 and recorded as done. Verification passed 106 focused tests, 3,045 Server tests with 25 pre-existing skips, zero build warnings, a clean LiveSidecar build, and the 1/1 Redis expiry/restart proof.

**Acceptance Criteria:**

**Given** an admission reaches durable terminal finalization
**When** retention is calculated
**Then** non-commit mutation replay expires at exactly 86,400 seconds, commit replay expires at `DateTimeOffset.AddYears(7)` including leap-day behavior, and retention starts only at finalization
**And** effective time is monotonic as `max(lastObservedAt, TimeProvider.GetUtcNow())`, so clock rollback cannot extend executability or recreate fresh state.

**Given** terminal replay state approaches expiry
**When** time is one tick before, exactly at, or one tick after `expiresAt`
**Then** replay occurs only before the boundary and `now >= expiresAt` is expired
**And** a durable reminder is armed before terminal state is saved so compaction occurs across restart without waiting for key reuse.

**Given** terminal replay expires
**When** compaction commits
**Then** one atomic actor turn removes replay payload and live intent digest and replaces them with the exact AD-25 tombstone fields: schema version, expired state, tenant partition, key digest, verification tag, digest-key version, retention class, first-consumed time, replay-expired time, and monotonic last-observed time
**And** no fence, payload, intent, secret, execution checkpoint, or delete-before-replace window exists.

**Given** equivalent or different intent, operation, target, or retention tier reuses a tombstoned key
**When** admission classifies it
**Then** expiry precedence runs before semantic comparison and every request returns the same HTTP `409` `idempotency_key_expired`, `retryable: false`, `clientAction: refresh_state_then_submit_with_new_key`, with no `Retry-After`
**And** it performs zero aggregate, domain, provider, repository, projection, audit, scheduling, status, archive, or other protected work.

**Given** a signed execution or reconciliation context was issued before terminal expiry
**When** it is used after admission becomes terminal, expired, compacted, redirected, or promoted
**Then** immutable signature verification is followed by durable current-authority validation and the context is rejected before every protected boundary
**And** a valid historical signature never proves current execution authority.

**Given** a tenant is active, entering deletion, retained, held, or purge-eligible
**When** admission, legal hold, retention, or purge runs
**Then** the tenant lifecycle actor serializes active admission with deletion entry, preserves tombstones for tenant lifetime plus 400 days after approved deletion-workflow entry, pauses/resumes the remaining interval during legal hold, and acknowledges purge only after eligible evidence and aliases are removed
**And** only active tenants admit work; corruption, contradictory timestamps/hold state, or a race blocks deletion and readmission rather than producing missing.

**Given** a purger processes eligible tenants
**When** destructive actor turns execute
**Then** work is bounded, cancellable between turns, lifecycle eligibility is revalidated in the serialized turn, and key-retirement references remain until purge acknowledgement
**And** compaction, hold, deletion, and purge races can never recreate executable admission state.

**Given** Story 4.12 validation runs
**When** fixed/calendar retention, boundary ticks, clock rollback, reminder ordering, cross-tier/intention indistinguishability, currentness, lifecycle, legal-hold, corruption, purge races, restart, Redis state, and zero-work fixtures execute
**Then** retained state contains only the expected tombstone after expiry/restart and all exact boundaries pass
**And** this story makes no legacy-migration, multi-host closure, UI, or final OQ8 availability claim.

### Story 4.13: Legacy Admission Migration And Fail-Closed Reconciliation

As a platform maintainer,
I want legacy admission state migrated only when one authority is provable,
So that ambiguous history cannot become executable fresh work.

**Requirements coverage:** Primary ownership of the closed-inventory, legacy-migration, redirect, rollback, and fail-closed reconciliation slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-5, AD-10, AD-12, and AD-25. Inventory is evidence, never execution authority; the durable legacy-source redirect is the irreversible boundary.

**UX coverage:** No UI implementation. Unknown, unsupported, ambiguous, corrupt, collision, unavailable, expired, and inconsistent migration outcomes remain stable, bounded, and support-safe without revealing raw source keys, intent, protected results, or migration internals.

**Dependencies:** Completed Story 4.12 expiry/tombstone/lifecycle behavior and the full preceding 4.9–4.11 authority chain.

**Historical reconciliation:** Retained as Story 4.13 and recorded as done. Focused coordinator/fencing/handler/inventory gates, full Server tests, zero-warning build, diff hygiene, and live DAPR/Redis migration-restart persisted-state proof were recorded under the frozen specification; no Story 4.14 multi-host closure is claimed.

**Acceptance Criteria:**

**Given** legacy admission records may exist for a tenant
**When** the versioned inventory is closed
**Then** an immutable manifest binds tenant, supported scan/schema/key versions, every known source aggregate identity, protected aliases, exact logical-result evidence, ambiguity, and migration phase
**And** absence means `NoLegacy` only after a valid closed inventory or explicit clean-install policy, never because a scan, source, or version is unavailable.

**Given** a closed entry references an exact supported self-describing legacy source
**When** migration begins
**Then** read-only inspection proves source tenant, schema, identity, result, expiry/consumption, aliases, and checkpoint before a non-executable target is prepared
**And** missing fields are never manufactured and raw source-state keys or protected payloads never enter diagnostics or evidence.

**Given** exact migration proceeds
**When** each durable phase advances
**Then** the protocol is prepare target, hash-bound target acknowledgement, payload-free non-executable source redirect, inventory/directory authority flip, target activation, and exact logical replay
**And** every checkpoint is persisted and revalidated before the next phase so only one authority is executable.

**Given** failure, restart, response loss, or digest rotation occurs during migration
**When** recovery resumes
**Then** the target and aliases remain pinned to the migration identity, each phase is idempotently reproved, and pre-redirect recovery may remove only the unactivated prepared target
**And** after the source redirect, rollback is forbidden and reconciliation proceeds forward to the already-bound target without deleting source evidence first.

**Given** a `Migrated` marker or directory target is observed
**When** completion is validated
**Then** matching source redirect, target acknowledgement, activation, inventory phase, and directory authority must all agree before replay or new work
**And** an incomplete or contradictory marker preserves evidence and fails closed rather than granting authority.

**Given** state is unclosed, uninventoried, ambiguous, cross-tenant, unknown-schema/version, malformed, colliding, unavailable, expired, or inconsistent
**When** admission or reconciliation runs
**Then** it performs only bounded read-only diagnosis or an approved already-checkpointed resume, returning the stable unsafe/collision/conflict/unavailable/expired outcome
**And** it never becomes missing, promotes speculatively, invokes protected work, or discards consumed-key knowledge.

**Given** tenant deletion, legal hold, purge, or key retirement overlaps migration
**When** the lifecycle actor evaluates the next phase
**Then** migration is serialized with active-tenant authority, inventory/alias references prevent premature purge or retirement, and later rotation follows only a proven redirect chain
**And** cross-tenant authority, dual execution, and lifecycle bypass remain impossible.

**Given** Story 4.13 validation runs
**When** every supported/rejected legacy shape, manifest corruption, cross-aggregate ambiguity, phase crash, rollback boundary, forward recovery, rotation, expiry, purge, exact replay, leakage sentinel, zero-downstream, and Redis restart fixture executes
**Then** persisted target/redirect/inventory/directory state proves one executable authority and unchanged logical replay
**And** no raw idempotency key, canonical intent, digest material, protected result payload, or raw source key appears in state, logs, errors, metrics, traces, or evidence.

### Story 4.14: OQ8 Multi-Host Production Evidence

As a test and operations owner,
I want durable admission proven across independent EventStore hosts,
So that same-process fixtures cannot masquerade as production-path idempotency evidence.

**Requirements coverage:** Primary ownership of the production-equivalent multi-host evidence and machine-readable packet slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-5, AD-9, AD-10, AD-12, and AD-25. The approved profile is `oq8-postgresql-v1`: DAPR 1.18.x, component `statestore`, `state.postgresql` with `actorStateStore: true`, production resiliency, and at least two EventStore hosts with independent sidecars sharing one PostgreSQL backend.

**UX coverage:** No UI implementation. Captured outcomes and diagnostics are support-safe, bounded, and machine-readable; protected identifiers, inputs, results, secrets, and private paths are excluded before hashing or retention.

**Dependencies:** Completed Stories 4.9–4.13 and their immutable behavior/evidence contracts.

**Historical reconciliation:** Retained as Story 4.14 and recorded as done against source baseline `e60a3777c581d70b62f67173ccc2372b5b64a425`. The exact production matrix passed without skips; 21 deterministic methods/33 cases passed without skips; Server, Release, diff, and packet-validation gates passed. The current validator still passes locally, while the integration workflow's shallow Git checkout remains a disclosed reproducibility risk that Story 4.15 must resolve or independently disprove before closure.

**Acceptance Criteria:**

**Given** the `oq8-postgresql-v1` fixture starts
**When** topology identity is inspected
**Then** two EventStore nodes and their DAPR sidecars run as independent OS processes, the actual Sample boundary is exercised, both share the tracked PostgreSQL actor state component and resiliency policy, and process/runtime/artifact identities are captured
**And** same-process hosts, direct actor calls, mocks, or a different state component remain supporting evidence only.

**Given** equivalent and different writers race from separate hosts
**When** admission, fencing, aggregate execution, and terminal replay complete
**Then** PostgreSQL before/after state and atomic boundary counters prove one canonical identity/fence, exactly one eligible protected execution, exact logical replay for equivalents, permanent conflict for different intent, and zero work for every non-execute request
**And** observations remain valid through owner-controlled crash points, process/sidecar restart, host failover, and response loss.

**Given** recoverable or unknown outcomes are induced
**When** another node takes over
**Then** recoverable work resumes the persisted checkpoint with the current fence, unknown outcome performs read-only reconciliation or remains blocked, and terminal state replays exactly
**And** uncertainty never creates a new execution identity, fence, reservation, aggregate mutation, or external effect.

**Given** mutation/commit retention reaches one tick before, exactly at, and one tick after expiry under concurrent requests
**When** autonomous compaction and restart occur
**Then** exact tier retention, inclusive expiry, atomic live-to-minimal-tombstone state, equivalent/different expired indistinguishability, and never-missing behavior are evidenced
**And** deterministic time support is clearly labeled while durable PostgreSQL state and restart observations remain production-path proof.

**Given** digest rotation/promotion, collision, migration, deletion/legal hold, purge, or key retirement is interrupted
**When** independent hosts continue
**Then** directory, inventory, redirect, lifecycle, and reference state prove one canonical authority, safe checkpoint recovery, correct refusal, and no dual execution
**And** corrupt, unavailable, ambiguous, collision, unknown-version, or unsafe state fails closed with zero protected work.

**Given** protected sentinels and structural database snapshots are captured
**When** the evidence bundle is sanitized
**Then** only invariant-bearing structural projections, hashes, counts, commands, bounded diagnostics, environment/runtime versions, source/input/artifact identities, timestamp, limitations, and review boundary are retained
**And** sentinel scanning proves raw keys, canonical intent, protected results, credentials, concrete user/tenant IDs, and private paths are absent before manifest hashing.

**Given** `_bmad-output/implementation-artifacts/4-8-eventstore-oq8-platform-evidence.yaml` and its Story 4.14 evidence tree are validated
**When** `tools/validate-oq8-platform-evidence.py` and CI reproduction run
**Then** the exact live method, complete deterministic support set, source tree/history, profile, commands/results, hashes, matrix, limitations, and no-closure declaration agree and any placeholder, drift, omission, leakage, checksum mismatch, shallow-history gap, or unsupported claim fails closed
**And** capture is uploaded only after successful validation with sufficient Git history to reproduce all bound identities.

**Given** Story 4.14 completes
**When** the packet is handed to Story 4.15
**Then** it remains evidence-ready only and claims no release/pin, Epic 4 closure, Folders mutation, or Folders OQ8 availability
**And** publication, push, submodule movement, external identity handoff, and final review require their separate authorities.

### Story 4.15: OQ8 Platform Closure And Handoff

As an EventStore platform owner,
I want one reviewed OQ8 platform closure packet,
So that downstream consumers receive an exact, non-overstated durable-admission capability.

**Requirements coverage:** Primary ownership of the EventStore OQ8 platform-review, source-only handoff, and final platform-evidence slice of FR27, NFR7, and NFR16.

**Architecture constraints:** AD-5, AD-10, AD-12, and AD-25. EventStore platform completeness, release authority, runtime/package pinning, and Folders-owned final closure are separate decisions.

**UX coverage:** No UI implementation. The handoff and validator emit bounded support-safe failures and preserve the exact limitations operator/consumer documentation must present; unavailable authority is never rendered as capability availability.

**Dependencies:** Completed Story 4.14 packet and independently completed Stories 4.9–4.13.

**Current reconciliation:** Story 4.15 is `done`. The active v4 source-only packet carries three fresh approvals over review subject `8ea55fa110380f1fe3de65089fd52adcb77d612631e9b363e0e352c65a11b25b`, preserves v3 byte-for-byte through completed-v3 commit `d578e7626df1d8afeada440c7989eb04ba2bdfe6`, and validates the mutable lifecycle record only after the complete packet. The record and sprint row now select the exact closed `done`/`done` pair. This bounded EventStore-platform completion grants no external, release, package, registry, deployment, runtime-pin, consumer-migration, final-consumer, or Folders-closure authority. Epic 4 remains in progress because Stories 4.5–4.7 are not complete.

**Acceptance Criteria:**

**Given** Stories 4.9–4.14 request platform closure
**When** the invariant crosswalk is assembled
**Then** every OQ8-1 through OQ8-8 invariant maps to the exact child story, design version/digest, command/test count, production/deterministic observation, limitation, evidence path, and SHA-256 digest
**And** historical Story 4.8 checkboxes, malformed metadata, copied summaries, or missing/rejected child evidence grant no completion.

**Given** the immutable Story 4.14 capture is consumed
**When** Story 4.15 adds closure evidence
**Then** the original seven-file capture and manifest remain byte-unchanged while a separate checksummed closure layer binds capture, crosswalk, source/artifact identity, limitations, validator, workflows, tests, public documentation, and pre-review execution
**And** pending history is preserved rather than rewritten inside the capture.

**Given** source-only capability identity is selected
**When** the landed and current repository state are verified
**Then** landed commit `4b0a7b1d3628a857f131cfbff99030714aefc747`, its exact tree, all 26 landed paths, runtime artifact hashes, and all 24 non-evolved current capability paths are independently proved with ancestry and byte equality
**And** intentionally evolved workflow/validator paths are separately content-bound; later unbound repository work cannot expand the approved source boundary.

**Given** the approved OQ8 design bytes are not tracked in EventStore
**When** the review subject is created
**Then** it preserves design version `1.0.0` and SHA-256 `1a55b0302e91233e12db91e6e245f0a22d6bf13fcf6cdf5ee0cbe5759f08dcd8`, explicitly records that Folders must provide and verify the design bytes, and binds every other retained input by digest
**And** EventStore does not fabricate, recreate, or claim to have rehashed unavailable Folders authority.

**Given** architecture, security, and test review is requested
**When** receipts are validated
**Then** exactly Winston/System Architect, the Security Reviewer, and Murat/Test Architect approve the same recomputed review-subject digest and accepted-limitations digest with their named scopes and explicit source-only outcome
**And** a missing, stale, mismatched, self-declared, unbound, or non-approved receipt fails closure without exposing protected content.

**Given** the closure validator and contract suite run
**When** manifests, YAML, source, lifecycle, receipts, authority fields, public docs, dependencies, and adversarial fixtures are evaluated
**Then** exact bytes and bounded schemas pass while drift, omissions, duplicate/malformed YAML, hidden bound-path changes, dependency/bootstrap errors, leakage, placeholders, excessive input, or an overstated claim fails closed with a support-safe field/reason
**And** sufficient Git history is available to reproduce every bound commit/path proof in local and CI execution.

**Given** the packet is approved for EventStore platform completion
**When** the source-only handoff is consumed
**Then** it instructs Folders to install the pinned validator requirements, validate unchanged capability paths, independently verify its design bytes, and use only the exact landed EventStore source identity
**And** Folders retains its canonical evidence and final cross-repository decision; EventStore does not claim Folders OQ8 closure.

**Given** authority fields are inspected
**When** Story 4.15 or its handoff is cited
**Then** only `eventStorePlatformComplete: true` and `handoffMode: source-only` may be true
**And** release, package, registry, deployment, runtime-pin, consumer-migration, external-repository, final-consumer, and Folders-final-closure authority remain explicitly false unless separately granted outside this story.

**Given** Story 4.15 completion is requested
**When** the current packet, receipts, source/path identity, CI reproducibility, public docs, and lifecycle trackers are revalidated
**Then** the spec, packet, sprint tracking, and epic plan must agree on the same truthful status before `done`
**And** any unresolved contradiction or later drift keeps Story 4.15 in review without invalidating preserved historical evidence or closing unrelated Epic 4 backlog work.

### Story 4.16: Append Write-Once Conformance Through Atomic Conflict Protection

As an operator,
I want conflicting event writes and stale actor-state batches to be rejected atomically through the owning Dapr actor boundary,
So that committed events and their coupled state cannot be silently overwritten during raw writes or failover.

**Requirements coverage:** Primary OR4, NFR7 class (c), and SM11; gate G-APPEND. Story 4.5's capture and DW-326 remain observational inputs only.

**Architecture constraints:** AD-1, AD-5, AD-12, AD-26 (once ratified) and AD-34. AggregateActor remains the sole event-append coordinator and mutations remain IActorStateManager-owned. Revision conditions, create-once events and the full staged batch commit or reject in one qualified Dapr component transaction. No application SQL, provider credentials/private keys, new writer service, proxy, policy engine or general activation-epoch system is introduced.

**Dependencies:** A supported Dapr SDK/runtime/component capability with mandatory semantics is a blocking delivery dependency; the inspected combination does not supply it. Stories 3.17/3.21 define the required Dapr operations and versions and evaluate Platform-executed qualification, including raw-call bypass and existing erasure-authority enforcement; Platform supplies the concrete profile environment and EventStore supplies logical application assertions. Disposable feasibility may precede ratification. Only a credible mechanism proceeds to the separately owned 5.6/5.7 isolation, reader/default/data migration, guarded initialization and rollback work. Final conformance consumes those deliveries, exact Platform rehearsal, ratified AD-26, 3.18 compatibility and existing AD-12/9.2 assurance. Runtime-minor or bound-input changes require re-proof; no unqualified provider or mixed old/new writer is silently supported.

**Delivery intake (2026-11-09 readiness correction).** Delivery remains blocked on a supported released Dapr SDK/runtime/component combination implementing the complete approved contract. EventStore's persistence owner coordinates 3.17/3.21's capability intake and logical acceptance suite. Platform acceptance of concrete qualification execution is pending and is distinct from capability availability. Record the accepting owner, owning work reference, exact supported profile and contract version, prerequisites, supplied controls and acceptance command before execution. An unaccepted intake, missing control, unsupported primitive or unqualified erasure verifier leaves the affected lane blocked. Planning approval neither supplies owner acceptance nor permits migration around an assumed feature. Private runtime builds, provider exceptions and new activation fencing require separate exact-scope decisions. The owning spec records the complete prepared Platform/Builds request from the [approved readiness proposal](sprint-change-proposal-2026-11-09-readiness-recovery.md#p1--story-416-concrete-delivery-intake-and-stop-conditions).

**Execution ownership (2026-11-09 course correction).** EventStore's contract tests are backend neutral and use supported Dapr APIs and owning-actor readback against each explicitly supported Platform-supplied profile. Platform owns infrastructure lifecycle, concrete component configuration and bounded host/fault controls. Existing PostgreSQL/Redis fixtures and earlier observations remain historical inputs; future infrastructure execution follows Platform's accepted scope. A missing mandatory primitive remains a blocker, and a pass on one concrete profile proves no other profile. The owning spec's Current Qualification Ownership section governs this handoff without changing the production, migration, private-build or provider-exception gates.

**Owner decision (2026-11-01):** “approve and accept” accepts the [sprint-change-proposal-2026-11-01-story-4-16-atomic-conflicting-writes.md](sprint-change-proposal-2026-11-01-story-4-16-atomic-conflicting-writes.md) scope, supported-Dapr dependency strategy and the proposed existing-erasure-capability transport/HMAC-verifier custody extension. It renegotiates the prior envelope-only intent while retaining the full no-loss requirement and 5.6/5.7 ownership. Scope acceptance is not delivery, production profile selection, a private-runtime-build decision or authenticated per-role AD-26 ratification. No runtime implementation, key distribution, migration or deployment occurs in this planning application.

**Commit contract:** The owning [Story 4.16 specification](../implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md) defines the approved contract. Preserve read-bound actor revisions, atomic first initialization, nonregressing stream sequence, create-once event identity even with a current ETag, metadata-only revision checks, the existing atomic event/checkpoint/snapshot/publication/witness batch, and fail-closed unknown-outcome reconciliation. Same-identity raw requests cannot omit protection, relabel events, delete then recreate history, or set TTL to bypass it. Governed erasure remains available through its existing authority, with the accepted custody extension subject to exact capability/trust qualification; do not add another issuer or ledger. Revision CAS does not promise that a winning activation is the newest placement owner; current AD-5 admission remains mandatory.

**Acceptance Criteria:**

All prevention oracles use fresh logical reads through the owning Dapr actor boundary after clearing cache or restarting the reader. Compare exact event identity and content, metadata, snapshot sequence, pipeline, publication/recovery ownership and the existing witness as applicable. A mock, HTTP status or physical-store snapshot alone cannot pass these criteria. Execute the same logical Dapr contract suite on each explicitly supported Platform profile and bind its loaded identities; a pass on one profile supplies no result for another profile or arbitrary Dapr backends.

| AC | Given / when | Required result and reuse |
| --- | --- | --- |
| AC1 Lawful operations | Protected mode; lawful append, zero-event command, snapshot, publication/recovery and restart | All retain their established behavior and atomic state. Reuse `AggregateActorIntegrationTests` and `Events/SnapshotIntegrationTests` in LiveSidecar.Tests; existing Server.Tests failure/recovery lanes provide focused regressions. |
| AC2 Existing event | Actor has committed event N; same-identity/token raw transaction attempts replacement, including current/stale/omitted ETags and caller flags | Every replacement fails; original bytes/identity remain. Exercise both exposed actor transports and any generic-state/bulk/transaction alias that can reach the target; if no alias is reachable, prove that denial with a separate lawful generic-state control. Extend the existing append-race test infrastructure. |
| AC3 Raw-first race | Suspend actor after its source-state read; raw contender attempts the overlapping write; release actor | An unguarded contender is refused, or a correctly guarded first commit is retained and the stale actor batch is rejected. No acknowledged durable event disappears. Reuse `AppendDurabilityRaceControl`, `AppendDurabilityRaceSession` and the existing classifier's synchronization checks. Test both commit orders and a new empty stream. Never overwrite to make the lawful actor win. |
| AC4 Atomic rollback | Multi-event batch; a later event identity already exists or revision is stale; earlier operations have been attempted | No new event, metadata advance, snapshot/checkpoint, publication entry, receipt or witness from the losing batch persists. Exercise a collision late in the operation order. Reuse the actor fixture plus `AggregateActorInfrastructureFailureTests` patterns; fresh logical end-state through the owning Dapr actor boundary on the Platform-supplied qualification profile is mandatory; backend diagnostics cannot satisfy this oracle. |
| AC5 Failover overlap | Two independent hosts; suspend old writer after its read; placement disconnect/rebalance permits successor commit; resume old writer while its Dapr persistence path to the backing store remains usable | Old revision cannot commit; successor event and coupled state survive. Repeat reversed ordering: exactly one overlapping batch wins, with no overwrite. Reuse the existing race gates and independent-host controls supplied by Platform. Platform owns bounded partition/resume fault execution; module tests use logical actor readback. Attribute rejection to the mandatory revision check; a transport, startup or backing-store outage cannot satisfy this oracle. Killing the old process alone does not prove stale-writer rejection. |
| AC6 Unknown outcome | Commit succeeds but acknowledgement is lost; or cancellation/readback is unavailable | Exact original committed batch is recovered once; ambiguous/unavailable results fail closed. No blind reappend, fabricated conflict success or duplicate publication/effect. Reuse the existing commit-witness/pipeline/publication inspection and infrastructure-failure fixtures, adding a live acknowledgement-loss case. |
| AC7 Erasure | Valid existing lifecycle request versus invalid/expired/cross-aggregate/replayed authority, raw DELETE, delete+insert and TTL | Governed erasure remains resumable and reads back absent event bodies. Invalid/raw destructive calls fail. A stale pre-erasure append cannot recreate the erased history. Reuse existing trusted-effect lifecycle/erasure assertions against the Platform-supplied profile through the owning Dapr actor boundary; the DataContract serialization test alone supplies no enforcement proof. Do not expand this into the full AD-30/GDPR workflow. |
| AC8 Isolation | Other app principal, alternate component target, same app ID in another namespace/environment | All cannot mutate the actor target beside a lawful control, under delivered 5.6/5.7 bindings. Keep those prerequisites and their OQ8 regression mandatory. |
| AC9 Upgrade/restore | Existing history without revision state, two initializing writers, old runtime/SDK writer, mixed guard configuration, restore and rollback | Existing event bytes remain; initialization is atomic; unsupported/mixed writers fail readiness or writes. Restore revisions and erasure state consistently. Package-only consumer/read/snapshot behavior passes 3.18; migration/rollback observations stay owned by 5.6/5.7/7.22. |
| AC10 Falsification | Remove the mandatory check or create-once rule on a disposable candidate; repeat its exact adversary | The corresponding prevention test fails while the intact lawful control passes. Separately removing revision CAS must expose stale metadata-only commits; removing create-once must expose replacement even with a fresh revision. A startup failure proves neither. Platform executes separately authorized disposable mutation/fault setup under the existing conventions; EventStore supplies the corresponding Dapr assertions. No production bypass switch is shipped, and this criterion selects no private runtime build or provider exception. |
| AC11 Final gate | Exact qualified SDK/runtime/component, complete writer inventory, delivered prerequisites and ratified canonical profile | Every applicable prevention/erasure/failover/compatibility test passes on the production path with existing AD-12/9.2 assurance. Unknown capability, unavailable lane or an unguarded writer keeps G-APPEND FAIL/BLOCKED. Runtime-minor or bound-input changes require re-proof. |

**Current reconciliation (2026-11-09):** Backlog, with approved scope and amended planning only. The coarse API-group policy is rejected; this does not prove every possible envelope impossible. Mandatory Dapr conflict capability, erasure enforcement, prerequisite delivery and final conformance remain undelivered. Keep the existing story key/path and lifecycle values. Historical 4.5 observations and 4.9–4.15 authority boundaries are unchanged; deleted evidence machinery stays deleted. The approved delivery intake is recorded outside frozen intent; Platform acceptance and execution remain pending.

**Current reconciliation (2026-11-25):** Backlog. Dapr runtime 1.19.2, components-contrib 1.19.2 and .NET SDK 1.19.1 make optional ETag and `first-write` checks consistent, but the actor path still has no mandatory revision or create-once condition ([4.16 recheck](../implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md#capability-recheck--1192-tuple-2026-11-25)). Platform's PLAT-ES416-QH Q2 R4 design awaits receipts R-P1, R-B1 and R-E1. On 2026-11-25 the owner selected capability path A, a supported upstream Dapr release, with the first Dapr 1.20 release candidate as its review trigger, and deferred R-E1 until a candidate exists ([proposal](sprint-change-proposal-2026-11-25.md)). G-APPEND remains FAIL/BLOCKED.

**Current reconciliation (2026-11-29):** Backlog (**Path C1 architecture amendment complete**). Per [sprint-change-proposal-2026-11-29-readiness-decisions.md](sprint-change-proposal-2026-11-29-readiness-decisions.md), the owner superseded 2026-11-25 Decision D1 (Path A / Dapr 1.20 RC wait; upstream issue `dapr/dapr#11244` stays open as future reference only) and selected **Path C1 (PostgreSQL storage-level immutability trigger + `StateRevision` CAS + 5.6/5.7 DB role isolation under an AD-34 PostgreSQL profile exception)**, retiring the in-`daprd` HMAC verifier requirement. On `2026-11-29`, `bmad-architecture` finalized the amendments to `AD-5`, `AD-24`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml` (`postgresql-append-write-once-trigger`). Next step: update `spec-4-16` frozen intent and `AC1–AC11` via `/bmad-spec` for Path C1 implementation. `G-APPEND` remains `FAIL/BLOCKED`.

### Story 4.17: OQ8 Governing-Design Authority Import

As an architecture owner,
I want the OQ8 governing design reproducible inside EventStore,
So that governing-design availability can be verified offline with its owner's copying permission.

**Requirements coverage:** Primary OR11 and the authority-availability part of G-OQ8. Supporting FR27, NFR7 and NFR16. Story 4.14/4.15 historical results remain bounded and are not reopened.

**Architecture constraints:** PRD §1.1 and AD-25 bind this complete identity; AD-12 governs proof.

<!-- oq8-governing-design:begin -->
```text
source-repository: github.com/Hexalith/Hexalith.Folders
source-path: docs/exit-criteria/oq8-idempotency-design.md
source-commit: a9cfea91c8a987ef7a836c216e633a92321fc3c2
design-version: 1.0.0
design-sha256: 1a55b0302e91233e12db91e6e245f0a22d6bf13fcf6cdf5ee0cbe5759f08dcd8
local-design: docs/architecture/oq8/oq8-idempotency-design.md
```
<!-- oq8-governing-design:end -->

**Dependencies and current proof policy:** The exact source design and pinned MIT license are retained as immutable Git-object bytes with [owner-permission provenance](../../docs/architecture/oq8/README.md). The historical `4-8-eventstore-oq8-platform-evidence.yaml` remains tracked and unchanged. Under the October evidence simplification, this story/spec plus separate fixture/live CI outcomes supersede its validation requirements and replace deleted Story 9.1/default-validator machinery. Its referenced evidence tree remains removed; none of that machinery is recreated. Preserve remaining assurance and transition controls; no runtime or dependency change is authorized.

**Acceptance Criteria:**

**Given** the complete pinned design identity above and `LICENSE` from the same commit, SHA-256 `6af66baf053023d456706de321e3cea6a6edbb288ffec10f673186b1befe7ac2`
**When** the standalone EventStore check runs offline
**Then** it verifies the exact retained design and license bytes plus the explicit copying-permission basis without Folders, network access or submodule initialization.

**Given** provenance, PRD, architecture, epics, Story 4.17 and the new workflow
**When** any governed repository, path, commit, version, digest or local-design binding is missing or differs
**Then** fixed validator pins reject the mismatch with its file and field named, including coordinated provenance/document drift
**And** mutation tests prove missing, edited, truncated and newline-normalized design/license rejection and nonzero CLI exit codes.

**Given** the current AD-12 policy
**When** `.github/workflows/oq8-governing-design.yml` runs tests and default validation on pushes/PRs to existing CI target branches or manual dispatch
**Then** independent fixture and live-evaluation jobs check availability with read-only permissions, SHA-pinned credential-free checkout and no submodules, path filters or promotion; fixture failure cannot suppress the live PASS/FAIL report bound to source SHA and workflow digest
**And** proof remains in this spec plus CI, with historical Story 4.14/4.15 records, `.github/workflows/ci.yml` and `docs/ci.md` untouched.

**Given** passing authority-availability validation
**When** its result is recorded
**Then** only the verified availability gap closes, conditional on a passing dedicated CI run on delivered source
**And** runtime conformance, G-BASELINE, G-HIGH-RISK and other gates retain their dispositions; no readiness, release, deployment, consumer migration or Folders closure authority is granted.

**Current reconciliation (2026-11-29).** Done. The dedicated fixture and live evaluation jobs in `.github/workflows/oq8-governing-design.yml` passed on committed source (`44775644088`, `44726206620`, `44780280952`; PRD §1.1), and `spec-4-17-oq8-governing-design-authority-import.md` records `status: 'done'`. The previously skipped manual assured-decision seal job was retired on 2026-11-29 ([sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md)). Tracker synchronized to `done`. Each changed candidate still requires fresh hosted `oq8-governing-design.yml` checks; runtime conformance and Epic 4 completion remain separate.

<!-- Epic 4 story set confirmed complete for planning. -->

## Epic 5: Tenants and Administrators Are Protected by Fail-Closed Boundaries

Tenants and administrators receive consistent fail-closed authentication, authorization, tenant isolation, internal endpoint protection, and runtime topology enforcement.

### Story 5.1: Infrastructure Failure Cache Clear

As an operator,
I want infrastructure-failure rejection paths to clear staged actor state before committing,
So that a rejected outcome cannot accidentally flush partially staged events or metadata.

**Requirements coverage:** Primary ownership of the staged-state Phase 0 slice of FR26 and NFR7.

**Architecture constraints:** AD-5 and AD-12. `AggregateActor` remains the sole durable event-mutation coordinator and high-risk validation inspects the committed end state.

**UX coverage:** No direct UI implementation. Rejection details remain redacted and support-safe; a failed command must never be presented as having produced durable events.

**Dependencies:** None; this is a Phase 0 safe-fix gate. Later actor, Admin, or topology stories cannot substitute for its state-safety proof.

**Current reconciliation:** Story 5.1 is done (`spec-5-1` status `done` at review loop 7; reconciled 2026-09-08, correct-course OR3 - this paragraph previously said "remains backlog" and was stale planning text written before the story ran). The requirement it states was met rather than waived: completion was not inherited from Story 4.2 or from source inspection. Commit 57fa0909 added `AggregateActorInfrastructureFailureTests` and the surrounding drain/recovery lanes, which verify clearing order and persisted end-state independently through the actor path. One bookkeeping defect remains and is recorded here rather than silently fixed: the `## Auto Run Result` section appended to `spec-5-1` names story key `5-2-admin-endpoint-authorization-and-tenant-filters`, because the orchestrator's missing-marker repair synthesized it from the sibling spec. The marker is mislabelled; the frontmatter status, the review loop count, and the test evidence are Story 5.1's own.

**Acceptance Criteria:**

**Given** an aggregate command path has staged event, metadata, snapshot, pipeline, pending, or other actor-state changes
**When** rehydration, domain-service invocation, event persistence, or another pre-terminal infrastructure failure is classified
**Then** `StateManager.ClearCacheAsync()` completes before any rejection checkpoint, cleanup, idempotency/status result, dead-letter outcome, or `SaveStateAsync()` is staged or committed
**And** every production await uses `ConfigureAwait(false)`.

**Given** the cache has been cleared
**When** the support-safe rejected outcome is persisted
**Then** only the intended rejection/pipeline-cleanup state is committed and advisory status/dead-letter behavior follows its existing bounded contract
**And** no previously staged event, metadata, snapshot, publication index, drain, projection trigger, or pending-count mutation leaks into that commit.

**Given** the persistence-conflict path retries or exhausts its configured budget
**When** staged state may have come from the failed attempt
**Then** every retry and terminal-conflict transition uses the same clear-before-restage pattern as the infrastructure-failure path
**And** no earlier attempt's cached events or metadata can be committed by a later save.

**Given** cache clearing, dead-letter publication, checkpointing, cleanup, or final save fails
**When** the error is observed
**Then** the earliest causal failure and committed-state consequence are classified without exposing payload or secret data
**And** the implementation never reports that staged event state was safely discarded unless the post-failure durable inspection proves it.

**Given** focused tests inject failure only after concrete event and metadata values are staged
**When** the rejection path completes
**Then** call ordering proves clear-before-restage/save, actor state is reloaded or inspected, the original stream metadata/event keys remain unchanged, and only the permitted rejection state is observable
**And** tests that merely assert `ClearCacheAsync()` was invoked cannot satisfy acceptance.

**Given** Story 5.1 completion is requested
**When** infrastructure-stage, conflict-retry, conflict-exhaustion, clear failure, dead-letter failure, and persisted-state regression lanes run
**Then** the focused tests, full Server regression lane, and Release build pass with exact results and no warning regression
**And** no retry policy, event identity, append fencing, idempotency semantics, public contract, package, UI, or topology change is introduced.

### Story 5.2: Admin Endpoint Authorization And Tenant Filters

As a tenant administrator,
I want every Admin query and mutation to enforce authentication, role policy, tenant scope, and bounded input before application services run,
So that anonymous, cross-tenant, over-privileged, or resource-exhausting requests fail closed without disclosing protected data.

**Requirements coverage:** Primary ownership of the Admin HTTP-boundary authorization, tenant-filter, query-count, and request-size slice of FR26, NFR1, and NFR2.

**Architecture constraints:** AD-3 and AD-10. Public Admin endpoints require application-layer credentials plus current role and tenant authorization; denial precedes data access or mutation. Size and count limits are enforced at the HTTP boundary, not left to downstream services.

**UX coverage:** Restricted screens and actions show the canonical support-safe access-denied state without confirming that a hidden tenant or resource exists; focus returns to the initiating filter or action. Oversized requests show a concise validation failure without echoing raw payloads, while unavailable operations remain hidden, disabled, or explicitly `501` rather than appearing successful.

**Dependencies:** Story 5.1 establishes the preceding Phase 0 staged-state safety gate. This story does not depend on later authentication-host, internal-boundary, or topology changes and must preserve the existing Admin client contracts.

**Current reconciliation (2026-11-29):** Done. Following the 2026-10-08 re-derivation and review pass 3 (`review_loop_iteration: 3`, `followup_review_recommended: false`, `deferred: []`), `spec-5-2-admin-endpoint-authorization-and-tenant-filters.md` records `status: 'done'` with Admin Server, Host, UI, Release build, and `scripts/verify-admin-endpoint-inventory.py` verification. Custom Phase 4 seal prerequisites were retired on 2026-11-29 ([sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md)). Tracker synchronized to `done`. (All-host NFR3 conformance remains owned by Story 5.11, and storage-index tenant isolation by Story 5.15.)

**Acceptance Criteria:**

**Given** an anonymous caller requests an Admin stream, trace, command, tenant, projection, storage, backup, consistency, dead-letter, DAPR, health-detail, or type-catalog surface that is not an explicit public probe
**When** endpoint authorization executes
**Then** the request returns the configured authentication challenge without invoking an application service or disclosing tenant, resource, count, existence, payload, or diagnostic data
**And** no controller, OpenAPI convention, fallback-policy exception, or deployment setting silently makes that surface anonymous.

**Given** an authenticated caller lacks the endpoint role or requests a tenant outside their current authorized tenant set
**When** any read or mutation is attempted
**Then** authorization fails before query, command, state-store, actor, DAPR, export, import, or audit work begins
**And** global-administrator and tenant-scoped behavior remains consistent across route, query, body, and effective-tenant inputs without trusting caller-supplied administrator flags.

**Given** the Admin recent-commands query receives its count parameter
**When** the value is omitted, valid, zero, negative, or above the supported maximum
**Then** the controller applies the public default of `1000` when omitted and clamps every supplied value to the inclusive range `1..1000` before service invocation
**And** focused tests prove omitted=`1000`, zero/negative=`1`, values within `1..1000` unchanged, and values above `1000`=`1000` without allocating or retrieving an unbounded result set.

**Given** an Admin JSON-body endpoint other than `AdminBackupsController.ImportStream` for stream sandbox execution, projection reset or replay, consistency checking, tenant commands, dead-letter actions, storage snapshot-policy changes, backup export or admission, or crypto-shredding is available
**When** the request body is read
**Then** a default maximum of `1_048_576` bytes is enforced before deserialization or application-service invocation, the exact limit remains processable when otherwise valid, and the first larger body returns bounded HTTP `413` Problem Details
**And** representative mutation and sandbox integration tests prove no partial action, raw-body echo, exception text, or hidden resource disclosure.

**Given** `AdminBackupsController.ImportStream` receives an import body
**When** its size is exactly, below, or above `10 * 1024 * 1024` bytes
**Then** the exact and smaller valid bodies reach normal validation while an oversized body is rejected at the HTTP boundary with bounded HTTP `413` Problem Details
**And** this `10 * 1024 * 1024`-byte limit is the sole exception to the default `1_048_576`-byte Admin JSON-body limit
**And** no import service, state mutation, temporary unbounded copy, payload log, or tenant existence disclosure occurs for the rejected request.

**Given** a named endpoint has no body or its operation is unavailable in the current product boundary
**When** the request-limit matrix is reviewed
**Then** the endpoint, body shape, owner, and reason are recorded as not applicable, hidden, disabled, or `501` under the architecture contract
**And** documentation-only treatment is forbidden unless an explicit owner-approved deferred exception names the executable closure story.

**Given** the full Admin boundary matrix is exercised
**When** anonymous, insufficient-role, wrong-tenant, global-admin, valid-tenant, default-count, excessive-count, exact-limit, and oversized-body cases run
**Then** persisted and interaction evidence proves consistent fail-closed behavior across representative read, write, sandbox, and import endpoints
**And** Admin Server tests, OpenAPI authorization metadata checks, the full Admin regression lane, and Release build pass without weakening explicit anonymous health-probe behavior.

### Story 5.3: Production Authentication Guards And Secret Stripping

As a security operator,
I want production authentication to fail closed and committed configuration to contain no forgeable administrator identity,
So that development-only credentials or insecure token validation cannot leak into deployed environments.

**Requirements coverage:** Primary ownership of the production authentication and committed-secret removal slices of FR26, NFR3, and NFR4.

**Architecture constraints:** AD-10 and AD-16. Application-layer credentials are mandatory outside the three explicit health probes. This story adds explicit probe-anonymity metadata but does not introduce a new global fallback authorization policy; an already-protected representative Admin endpoint is the negative authentication control. If a fallback policy or another default-deny convention exists or is introduced separately, explicit probe anonymity lands in the same or an earlier slice and the default is never weakened to restore probe reachability.

**UX coverage:** Authentication and authorization failures render the canonical support-safe denied state and never expose bearer tokens, decoded claims, signing material, credential values, authority internals, or stack traces. Anonymous probe output is status-only outside Development.

**Dependencies:** Story 5.2 establishes the Admin endpoint matrix this host-level posture protects. This story is the authentication prerequisite for Story 5.5's internal/domain-service boundary.

**Current reconciliation (2026-10-07):** Story 5.3 is done for the hosts its spec binds. `spec-5-3` is `done` at review loop 8, and the owner set the tracker to `done` on 2026-09-10. This was reconciled by `sprint-change-proposal-2026-10-07.md` (OR15); the paragraph formerly described the loop-3 partial state from 2026-09-08. Commit `293c69c4` pins the authentication-contract regressions. Completion is bounded: it does not establish NFR3 conformance for Tenants, generated hosts, or future JWT-binding hosts. That all-host contract is owned by Story 5.11 under G-AUTH-HOSTS (OR23).

**Planning directive:** Treat this complete Story 5.3 definition and its acceptance criteria unchanged as the authoritative input for a fresh planning pass. Materialize a frozen implementation spec from this input before development is dispatched; this directive changes or waives no requirement.

**Acceptance Criteria:**

**Given** every committed configuration file, including clearly named Development configuration, plus every deployment template, reusable test fixture, and generated configuration artifact is inspected
**When** administrator authentication settings are enumerated
**Then** no signing key, password, username, bearer token, client secret, forgeable role/global-admin identity, decoded JWT payload, or other operational secret is committed
**And** Development and test credentials are supplied only through user-secrets, environment variables, ephemeral developer tooling, or runtime-generated fixtures; no committed credential value is permitted as a fixture or can be loaded as a non-Development fallback.

**Given** the EventStore gateway or Admin Server Host starts outside Development
**When** no trusted authority is configured, symmetric-key validation is selected, HTTPS metadata is disabled where metadata retrieval applies, or required issuer/audience values are missing
**Then** startup fails before readiness. Only an otherwise-valid symmetric configuration in a non-Production environment such as Staging may use the explicit override. In Production, symmetric mode fails startup with either flag value
**And** the bounded failure identifies the unsafe configuration field and remediation without printing secret values.

**Given** `Authentication:JwtBearer:AllowInsecureSymmetricKey` is enabled in Staging with an otherwise-valid symmetric configuration
**When** startup and authentication occur
**Then** the override emits a support-safe structured startup warning or equivalent audit signal and is limited to HS256 symmetric-key acceptance rather than bypassing issuer, audience, lifetime, signature, role, or tenant validation
**And** documentation and tests state that it is non-production/trusted-deployment behavior rather than a conforming production posture.

**Given** JWT bearer validation is configured outside Development
**When** token-validation parameters and authority metadata are evaluated
**Then** issuer, audience, signature, and lifetime validation are enabled, HTTPS metadata is required for authority/OIDC discovery, and clock skew is exactly 60 seconds
**And** authority/OIDC mode requires a nonempty explicitly configured `Authentication:JwtBearer:AllowedAlgorithms` list containing only asymmetric algorithms, with no implicit production default, while Development and break-glass symmetric mode accept exactly HS256
**And** a missing or empty required allowlist and tokens using `none`, the wrong symmetric/asymmetric family, or another non-allowlisted algorithm fail before claims transformation or endpoint execution.

**Given** `ServiceDefaults.MapDefaultEndpoints` maps `/health`, `/alive`, and `/ready` on any host
**When** endpoint metadata is built, whether or not that host currently applies a fallback authorization policy or another default-deny convention
**Then** each probe carries explicit `AllowAnonymous` metadata or a proven equivalent and does not depend on the absence of a fallback policy
**And** this story neither introduces nor weakens a global fallback policy; any separately introduced default remains fail closed for every endpoint without an intentional exemption.

**Given** explicit probe anonymity and the existing protected Admin endpoint authorization are active on the real Admin Server Host pipeline in Production mode
**When** an unauthenticated client calls `/health`, `/alive`, `/ready`, and a representative protected Admin endpoint
**Then** all three probes return their actual health status while the protected endpoint challenges the caller
**And** anonymous probe bodies disclose only `Healthy`, `Degraded`, or `Unhealthy` outcome/status—not component names, dependencies, connection targets, versions, tenant data, exception detail, or Development diagnostics.

**Given** Development mode uses the documented local symmetric-key path
**When** a valid development token and each unsafe production configuration fixture are exercised
**Then** local development authentication remains functional while absent authority, unapproved symmetric mode, insecure metadata, missing issuer/audience, weak key, missing or empty authority-mode algorithm allowlist, and non-allowlisted algorithm fixtures fail deterministically in their intended environments
**And** focused option tests, real-host authentication/probe tests, secret scans, the Admin Host regression lane, and Release build pass.

### Story 5.4: Admin Surface Safety Hygiene

As an administrator,
I want Admin tooling and documentation to avoid unsafe defaults and misleading operational guidance,
So that routine support workflows do not encourage accidental destructive action, insecure discovery, or invalid verification.

**Requirements coverage:** Primary ownership of the Swagger gate, destructive CLI confirmation, Admin correlation-identity, and test-guidance slices of FR26; supporting NFR1 and NFR4 through support-safe operator surfaces.

**Architecture constraints:** AD-10 and the platform identity convention. OpenAPI exposure is environment-safe, destructive operations require explicit human or automation intent, and EventStore message/correlation identities use ULID-safe handling where sortable envelope identity applies.

**UX coverage:** Destructive CLI commands refuse execution by default and present concise target, impact, required role, and confirmation guidance without exposing protected payloads. Non-interactive automation uses an explicit `--yes`/`--confirm` contract; a successful HTTP acceptance is described as initiated or accepted, never completed without evidence.

**Dependencies:** Stories 5.2 and 5.3 establish the authorization and host-authentication posture this surface must preserve. No later topology story may be used to waive these local safeguards.

**Current reconciliation (2026-10-07):** Story 5.4 is done. `spec-5-4` is `done`, and all 139 task and review items were checked after the 2026-09-22 chunked reviews. The tracker has been `done` since commit `fcd716c9`. This was reconciled by `sprint-change-proposal-2026-10-07.md` (OR15); the paragraph formerly said "remains backlog" and listed gaps from before implementation. The spec still sets `followup_review_recommended: true`. That recommendation is advisory, and no follow-up review has run. The spec did not cover the correlation criterion: the registered Admin Server Host middleware still uses `Guid.TryParse` and replaces a valid ULID, so FR26-C4 stays pending until deferred-work DW-549 delivers the AD-32 fix and a host-level regression; this story stays done.

**Acceptance Criteria:**

**Given** Admin OpenAPI and Swagger UI configuration is absent or uses its default
**When** Admin Server Host runs outside Development
**Then** the OpenAPI document and Swagger UI routes are not mapped unless a separately named, authenticated, operator-approved exposure option explicitly enables them
**And** Development may enable them intentionally while environment-specific real-host tests prove the Production route and asset set returns no documentation surface.

**Given** every Admin CLI command is inventoried and classified as read-only, dry-run, mutating, destructive, or unavailable
**When** a destructive operation such as projection reset, snapshot-policy deletion, backup restore/import, tenant disablement, dead-letter disposition, or an equivalent retained command is invoked without explicit `--confirm` or `--yes`
**Then** the process refuses before creating an Admin API request, prints a support-safe summary of the exact target and expected effect, and returns a documented non-success exit code
**And** an unavailable operation remains unavailable rather than using confirmation to make a stub executable.

**Given** a caller supplies the documented confirmation flag
**When** the command is otherwise valid and authorized
**Then** exactly one intended request is issued with the same typed contract as before, machine-readable output remains stable, and messaging distinguishes accepted/initiated from evidence-confirmed completion
**And** focused tests cover omitted, false, true, dry-run, unauthorized, cancelled, malformed-target, and repeated-invocation behavior for representative destructive command families.

**Given** Admin Server Host receives `X-Correlation-ID`
**When** the identifier is a canonical ULID, GUID text or another single 1–128-character ASCII alphanumeric-or-hyphen value that the AD-32 `CorrelationIdGrammar` accepts, or is blank, duplicated, oversized or malformed
**Then** the middleware preserves exactly one AD-32-valid value and otherwise generates a canonical ULID-safe replacement
**And** request items, response headers, logs, and downstream context use one bounded value without `Guid.TryParse`, header injection, ambiguity, or protected-data disclosure.

**Given** repository guidance describes test health and required validation
**When** the guidance is reconciled with tracked projects and current workflows
**Then** the stale statement that `tests/Hexalith.EventStore.Server.Tests` cannot build is removed or replaced with current evidence
**And** the deterministic Release gate, unfiltered Server.Tests lane, separate live-sidecar Integration Tests lane, prerequisites, and known limitations are described consistently without claiming a passing lane that was not executed.

**Given** Story 5.4 completion is requested
**When** Production/Development Swagger tests, the destructive-command classification and confirmation suite, correlation middleware adversarial tests, documentation link/path checks, CLI/Admin Host regressions, and Release build run
**Then** each safeguard fails closed and all executable commands and guidance agree with the same current contracts
**And** no authentication policy, tenant scope, public Admin DTO, API success semantics, or deferred-operation status is weakened.

### Story 5.5: Internal And Domain-Service Trust Boundary

As a platform security maintainer,
I want internal, domain-service, projection-notification, and admin-computation endpoints to require application-layer credentials,
So that sidecars, gateways, domain services, or external callers cannot mint trust from network position, headers, or wire flags alone.

**Requirements coverage:** Primary ownership of FR28 and the internal/domain-service/projection-notification slice of NFR1 and NFR2.

**Architecture constraints:** AD-3, AD-10, AD-16, and AD-18. DAPR ACLs and mTLS are defense in depth, not application identity; platform-owned routing headers cannot be caller-controlled; only `/health`, `/alive`, and `/ready` are explicitly anonymous and support-safe.

**UX coverage:** No new interactive screen. Denied internal or notification requests produce bounded, non-disclosing operator evidence; a rejected/forged projection callback cannot update SignalR clients, regenerate freshness evidence, or make the Admin UI present stale data as current or a command as completed.

**Dependencies:** Story 5.3 establishes production credential validation and explicit probe anonymity. Story 5.2's tenant/role behavior remains authoritative for public Admin surfaces.

**Current reconciliation:** Story 5.5 remains backlog. `DaprInternalAuthenticationHandler` currently allowlists a plaintext `dapr-caller-app-id` header and mints `global_admin` without independently proving sidecar origin; canonical domain-service routes are mapped without an application-credential requirement; `ProjectionNotificationController` has no application authorization attribute; and command/query transport contracts still carry administrator semantics into server routing.

**Acceptance Criteria:**

**Given** the DAPR internal authentication handler receives `dapr-caller-app-id`, forwarded identity headers, or another caller assertion
**When** no valid DAPR app API token, signed workload credential, mutually authenticated application identity, or approved equivalent independently proves the caller
**Then** the handler does not authenticate the request, create a system principal, or mint global-administrator, tenant, domain, or permission claims
**And** an allowlisted plaintext app ID, loopback address, DAPR port, proxy header, ACL success, or network location alone never satisfies the application-layer check.

**Given** a valid internal credential is presented
**When** its app identity, audience, expiry, signature/token, configured caller allowlist, and requested operation are evaluated
**Then** the resulting principal contains only server-derived workload identity and least-required scopes for that caller
**And** wrong app, wrong audience, expired, replayed where prohibited, duplicated, caller-injected, absent, or misconfigured credentials fail before domain, actor, query, state, or administrator work.

**Given** the Domain-Service SDK maps `/process`, `/replay-state`, `/query`, `/project`, `/project/v2`, reconciliation/rebuild descendants, and `/admin/operational-index-metadata`
**When** a request reaches any canonical or SDK-owned operational endpoint
**Then** one shared application-credential policy is required before model binding reaches domain execution or catalog disclosure
**And** SDK route-inventory tests fail if a future internal endpoint omits the policy or a host override replaces an SDK route with a weaker endpoint.

**Given** credential enforcement or a fallback/default-deny convention is enabled on a domain-service host
**When** anonymous callers reach `/health`, `/alive`, `/ready`, the root/status route if retained, and every protected route
**Then** only the three probes are explicitly anonymous and support-safe; the root is removed, protected, or returns no operational detail under an explicit contract
**And** the credential requirement is never weakened to make DAPR app-health or orchestration probes reachable.

**Given** a command, query, domain-service, or other wire envelope includes `IsGlobalAdmin`, `actor:globalAdmin`, `global_admin`, administrator-role, tenant-override, or equivalent caller-supplied assertions
**When** authorization context is created or propagated
**Then** wire assertions are ignored, removed, or treated as untrusted data and cannot grant access
**And** authorization truth is rebuilt from the currently authenticated gateway/workload principal and re-evaluated at protected boundaries without changing the stable public contract more broadly than required.

**Given** the projection-changed pub/sub endpoint receives a callback
**When** sidecar/pub-sub application identity and notification tenant/topic scope are validated
**Then** only an approved authenticated publisher for the matching tenant/topic may regenerate ETags or broadcast a bounded notification
**And** forged, external, mismatched, absent-credential, duplicated-identity, or unauthorized callbacks produce no actor call, freshness change, SignalR broadcast, resource-existence disclosure, or payload echo.

**Given** credential verification infrastructure is unavailable, malformed, stale, or ambiguously configured
**When** a protected internal request arrives
**Then** the boundary fails closed with bounded challenge/forbidden/unavailable semantics appropriate to the caller contract
**And** logs and traces retain correlation and reason classification without tokens, raw claims, protected payloads, secret values, or tenant inventories.

**Given** Story 5.5 completion is requested
**When** forged-header, valid-credential, wrong-caller, wrong-audience, expiry, duplicate-header, route-inventory, wire-admin-flag, projection-callback, probe, and infrastructure-failure suites run against representative real host pipelines
**Then** zero downstream execution and unchanged durable/freshness state are proved for every denial, while valid internal flows still work
**And** DomainService, EventStore Host, SignalR, Admin, integration, and Release gates pass without relying only on HTTP status codes or mock authentication calls.

### Story 5.6: AppHost Component Loading And Sidecar-Argument Parity

As an operator,
I want AppHost to load the intended DAPR components and per-resource sidecar options explicitly,
So that local sidecars cannot silently use generated, duplicate, unscoped, or differently addressed runtime components.

**Requirements coverage:** Primary ownership of the AppHost-loaded runtime slice of FR32, NFR2, and NFR17.

**Architecture constraints:** AD-5, AD-9, AD-12, AD-16 and AD-26. AppHost and DAPR YAML form one topology contract; runtime proof inspects actual annotations/arguments and loaded metadata; app-health targets the explicitly anonymous support-safe probe. Each actor-hosting app has its own scoped actor-state component and physical target; operational state and cross-app readers never widen actor-store access.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**UX coverage:** The Admin topology and health surfaces label resources from actual sidecar/component evidence. Missing, mismatched, generated-fallback, or unreachable topology renders `Unknown`, degraded, or unavailable with a bounded operator action—not a healthy/current claim based only on intended AppHost configuration.

**Dependencies:** Story 5.5 defines the internal credential boundary that this sidecar topology transports. Story 5.7 owns production YAML/ACL parity; Story 5.8 owns the combined drift gate.

**Owner / review boundary:** Winston (Architect) owns topology invariants; Amelia (Developer) reviews AppHost implementation and focused tests.

**Current reconciliation:** Story 5.6 remains backlog. AppHost resolves per-service access-control paths, an explicit isolated state-store YAML, placement/scheduler addresses, and app IDs, but it does not pass the tracked `pubsub.yaml` through `pubSubComponentPath`; the Aspire extension therefore generates a default Redis pub/sub component without the tracked scopes/metadata. Complete per-resource annotation and effective-argument parity has not been proved.

**Acceptance Criteria:**

**Given** the approved Story 4.16 mandatory conflict contract and a credible qualified candidate capability
**When** local module/Platform bindings and SDK/host defaults are migrated
**Then** guard mode and SDK/runtime/component versions agree with actual loaded sidecars, protected and operational/read-model bindings remain separate, and mixed or legacy unguarded writers fail readiness or protected writes
**And** reader/default/data migration and guarded initialization remain Story 5.6 local work with Platform composition; capability absence blocks migration rather than widening actor-state grants.

**Given** the EventStore AppHost builds its local distributed application model
**When** every app's actor-state and separately scoped operational/read-model components, `pubsub`, access-control configurations and resiliency resources are resolved
**Then** every intended tracked YAML file is resolved to one explicit canonical path, existence-validated, and passed to the owning Aspire/DAPR resource exactly once
**And** no same-named generated component, broad resources directory, copied fallback, or ambient working-directory discovery can override or duplicate it.

**Given** the Story 3.17 actor/writer/reader inventory
**When** module bindings and Platform's rendered local composition are compared
**Then** every actor-hosting app has exactly one actor-state component scoped to it alone, with a unique physical target and its own principal reference; EventStore keeps `statestore` and other names follow one namespace-unique convention shared with production
**And** different names or key prefixes pointing at the same writable actor target fail isolation; non-actor state uses separately scoped components.

**Given** existing Admin, command-status, checkpoint, DataProtection and other shared readers plus released SDK/host defaults
**When** actor-store isolation changes their bindings
**Then** Story 5.6 owns the reader/binding migration plan and implementation: operational data moves through separately scoped components and actor history is read through its owning actor boundary; dependent code/defaults and source-mode consumers are enumerated and verified
**And** Story 3.18 classifies public/configuration compatibility and verifies representative package-only consumers; additive bindings are preferred, breaking changes require their compatibility decision, and broad actor-store access is never a fallback. Admin actor inspection uses the supported owning-sidecar/actor path; absent owner binding yields LookupUnavailable without generic state access to constructed private actor keys. Denial, timeout or unavailable ownership evidence is never reported as NotFound or successful empty state; preserve tenant/role authorization, payload/snapshot redaction, cancellation and bounded timeouts.

**Given** each EventStore, Admin Server, Admin UI, domain-service, API, sample UI, and optional test-subscriber sidecar is modeled
**When** its annotations and effective arguments are inspected
**Then** app ID, app port ownership, DAPR HTTP port where fixed, access-control config, placement and scheduler endpoints, app-health enablement/path, component references, and required resiliency behavior match the named resource contract
**And** `/alive` is used for app health only under the explicit anonymous/support-safe contract from Story 5.3.

**Given** a resource is service-invocation-only or otherwise isolated from state/pub-sub
**When** its DAPR component references and resources paths are evaluated
**Then** it loads no state-store or pub/sub component and cannot gain access through a shared/generated fallback
**And** EventStore, Admin Server, domain modules, and the optional subscriber receive only their explicitly named component set.

**Given** the local pub/sub component is loaded
**When** its effective component metadata and scopes are compared with tracked `DaprComponents/pubsub.yaml`
**Then** dead-letter posture, publishing/subscription scopes, authorized app IDs, broker metadata ownership, and dev-only subscriber treatment are preserved
**And** the AppHost does not replace that contract with an unscoped toolkit-generated Redis pub/sub definition.

**Given** a component/config path is absent, duplicated, outside the approved source tree, unreadable, or resolves to a generated fallback
**When** AppHost validation or focused model tests run
**Then** the gate fails with the exact resource, option, expected canonical path/component, and bounded reason before a misleading healthy topology is emitted
**And** deny-by-default scopes, component isolation, ACLs, or probe policy are not relaxed to make startup or tests pass.

**Given** placement/scheduler endpoints are provided in containerized-host, native/slim, absent-default, malformed, or conflicting forms
**When** the AppHost resolves and applies them
**Then** every actor-capable sidecar receives the same validated effective addresses appropriate to the selected local runtime
**And** service-invocation-only sidecars do not acquire accidental actor/component access as a side effect.

**Given** Story 5.6 completion is requested
**When** `Hexalith.EventStore.AppHost.Tests`, structured AppHost model inspection, tracked component/config path scans, and a focused local sidecar startup/metadata probe run
**Then** actual loaded component identities and effective sidecar arguments agree with the modeled contract and no duplicate/fallback component exists
**And** Production YAML closure, deployment publication, and cross-surface parity are not claimed until Stories 5.7 and 5.8 complete.

**Shared-host reconciliation (2026-10-20):** Story 5.6 owns the module/component contract, while Platform owns the shared model and lifecycle. Compare that contract with Platform's canonical paths, rendered output and actual sidecars; a repository AppHost run remains own-repository evidence only. The approved [course correction](sprint-change-proposal-2026-10-20.md) supplies staged inputs without asserting production parity.

**Isolation delivery (owner, 2026-11-01):** Story 5.6 owns local module bindings, reader/default migration and the handoff to Platform composition; Story 5.7 owns production isolation and migration execution/rollback validation. These are Story 4.16 final-proof prerequisites. Candidate preparation may precede ratification; broader migration waits for a credible exclusion or atomic conflict-protection mechanism and separate execution authority. The 2026-11-01 atomic scope approval does not establish capability delivery or authorize migration execution.

### Story 5.7: Production DAPR Component And ACL Parity

As a deployment operator,
I want production DAPR components, subscriptions, resiliency, and access-control policies to match the approved runtime posture,
So that tenant isolation and allowed operations do not change between local proof and deployment.

**Requirements coverage:** Primary ownership of the production-DAPR slice of FR32, NFR1, and NFR2; supporting ownership of NFR17's component, resiliency, app-health, and secret-free topology posture. Story 7.6 retains primary ownership of OpenBao component, secret-scope, `secretKeyRef`, and real secret-retrieval closure.

**Architecture constraints:** AD-9, AD-10, AD-12, and AD-28. EventStore owns module topology contracts; Platform owns the shared composition, resolved hosted configuration and declarative Subscription rendering. Stories 5.6–5.8 compare owner contracts with Platform's model, rendered manifests and loaded sidecars; EventStore's own AppHost proves repository behavior only. DAPR ACLs are deny-by-default defense in depth and never replace Story 5.5's application credentials. Story 5.7 may prepare both candidate variants before selection, but final production parity binds the owner-selected Story 3.21 inputs, accepted Story 3.17 rows and exact Platform rehearsal, retaining AD-5 per-app physical actor-state isolation.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**UX coverage:** No new interactive workflow. Admin topology views derive deployed app IDs, component availability, scopes, and health from runtime evidence; missing or mismatched production configuration renders unknown/degraded/unavailable and never exposes connection strings, policy internals that aid attack, or hidden tenant/topic inventories.

**Dependencies:** Story 5.6 supplies module bindings and reader/default migration; Story 5.5 supplies protected application endpoints. Story 5.8 binds both to the drift gate; Story 5.14 owns application route policies. Disposable render/isolation experiments may run on the identified Story 3.21 candidate before ratification. Final parity and migration proof require accepted 3.17 inventory rows, qualified 3.21 inputs, the exact Platform rehearsal and ratified AD-26 profile; they are prerequisites for final Story 4.16 conformance. Story 7.6 retains OpenBao and secret custody.

**Owner / review boundary:** Winston (Architect) owns the production topology and ACL invariants; Amelia (Developer) reviews deployment YAML and structured validation.

**Current reconciliation:** Story 5.7 remains backlog. Production files are broadly scoped and ACLs default deny, but material parity gaps remain visible: production state-store templates omit the local `keyPrefix: none` posture; the Admin Server production ACL has no policy for the AppHost-modeled `eventstore-admin-ui` caller; production and local caller/resource inventories differ; and example subscription/pub-sub scopes and topic grants are not yet reconciled as one executable topology. OpenBao is absent by design until Story 7.6 and cannot be claimed here. **Scope extension (2026-10-07):** peer ACL deny rules for channel-only routes and actor methods, and qualification of actor-invocation restriction, were added by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 3). `/**` grants exist today in `deploy/dapr/accesscontrol.yaml` and four AppHost access-control files.

**Current reconciliation (2026-11-29):** Backlog. Architecture spine finalized (`architecture.md`, `status: final`) with four Story 5.7 scope bindings:
1. **AD-26 (`[ADOPTED]` 2026-11-29):** Production target is self-managed Kubernetes, per-app `state.postgresql` v1 (`actorStateStore: true`), **Kafka** MVP durable broker (RabbitMQ deferred), OpenBao, provider-neutral OIDC workload issuer, and `oq8-postgresql-v1`.
2. **AD-5 Path C1 (`sprint-change-proposal-2026-11-29-readiness-decisions.md`):** Platform provisions PostgreSQL role separation (`eventstore` runtime role DML-only, unable to alter/drop the DBA-owned Path C1 write-once trigger; `eventstore-admin` read-only `SELECT`) alongside per-app physical actor targets.
3. **AD-28 / AD-24 (`2026-11-29` Decision 2a):** EventStore maintainer owns the `Contracts`/`ServiceDefaults` asymmetric signing & Dapr-header execution-context contract (replacing the transitional symmetric AD-25 HMAC ring for actor contexts and gateway proofs) and enforcing signed, allow-listed execution contexts on every disclosing, admitting, or mutating actor method (`GetEventsAsync`, `RegenerateAsync`, admission, read, freshness, and platform-scoped actors, coordinated with `Hexalith.Tenants` for `ITenantValidatorActor`/`IRbacValidatorActor`); Story 7.6 owns OpenBao key custody/rotation and Story 3.18 classifies actor-interface compatibility.
4. **AD-36 / AD-26 (`2026-11-29` Decision 3b):** Platform deployment and Security own selecting and provisioning the provider-neutral production OIDC authority (supporting EventStore's RFC 9396 `authorization_details` profile `https://hexalith.com/security/workload-binding/v1`, `azp`, `eventstore:operation`, optional scopes, and lifetime ceiling), coordinated with `Hexalith.Tenants` to align global-administrator bootstrap consumption off Keycloak-specific ROPC (`grant_type=password`).

**Acceptance Criteria:**

**Given** Story 4.16's qualified mandatory SDK/runtime/component contract and existing history without protected revisions
**When** Platform rehearses guarded initialization, upgrades, migration, restore and rollback
**Then** initialization is atomic and never treats existing history as empty; old or mixed unguarded writers cannot commit, event bytes/identities remain stable, and revisions/erasure completion state restore consistently with actor state
**And** rollback limits are explicit, a binary downgrade cannot silently remove protection, and fresh multi-host OQ8 regression plus logical Dapr reader end-state pass before final 4.16 proof. Production target/principal isolation, migration execution and rollback remain 5.7-owned; reader/default work remains with 5.6 and custody with 7.6.

**Given** the approved deployable workload inventory is assembled
**When** EventStore, Admin Server, Admin UI, domain services, public API adapters, operators/subscribers, and any explicitly development-only resources are classified
**Then** every production app ID, receiving sidecar, caller relationship, component use, topic role, health path, and environment exclusion has exactly one owner and rationale
**And** a local-only test subscriber, Keycloak development resource, sample, or optional source-mode service is not silently granted production access.

**Given** every production state-store component is parsed structurally
**When** metadata and scopes are compared with the approved AppHost/runtime contract
**Then** component name, type/version, `actorStateStore`, key-prefix posture, authorized app IDs, backend-required metadata, and secret-reference ownership agree for each supported provider
**And** service-invocation-only workloads retain zero actor-state access; each actor-hosting app reaches only its own separately scoped physical actor target under AD-5. Shared operational-state readers use separately scoped components, never broadened actor-store grants; no inline credential or connection secret is committed.

**Given** the app ID, namespace, environment and actor-state component/target inventory
**When** Platform renders and provisions PostgreSQL isolation
**Then** each target declares `host`, `port`, `database`, `tableName` and its own `metadataTableName` as plain metadata, with least-privilege credentials through Story 7.6 secret references; no other component names that actor target and its credentials are granted to one app ID in one namespace/environment
**And** beside a valid writer, another app's principal and the same app ID in another namespace/environment cannot mutate that target; component names and key prefixes alone are insufficient and application code receives no provider credentials.

**Given** the reader/default migration from Story 5.6
**When** the changed production layout is rehearsed by Platform
**Then** Story 5.7 proves migration order, logical reader end-state, rollback/restore limits and fresh multi-host OQ8 regression on the changed profile before final Story 4.16 proof
**And** Story 3.18 covers package-only compatibility, Story 3.19 consumes the complete resolved profile, historical 4.14/4.15 observations remain historical, and no deleted packet/validator machinery is recreated.

**Given** every production pub/sub component and declarative subscription is parsed structurally
**When** publishing, subscription, component, tenant/topic, route, dead-letter, and authorized-app scopes are compared
**Then** only named publishers/subscribers can perform their approved operations, each subscription's app ID can actually load the component and receive its exact topic/route, and dead-letter access is separately authorized
**And** unset environment placeholders, example tenant topics, omitted scoping entries with default-open meaning, broad wildcards, or inconsistent provider variants fail deployment validation.

**Given** each production DAPR `Configuration` is evaluated
**When** trust domain, namespace, default action, caller app ID, operation path, HTTP verb, and action are resolved for its receiving sidecar
**Then** default and per-policy behavior is deny, only the approved caller-operation matrix is allowed, and every AppHost-modeled production invocation has an exact receiving policy
**And** `/**`, multi-verb, or other broad grants require an explicit architecture-approved bounded rationale and regression tests proving denied callers and operations remain denied.

**Given** production resiliency and app-health configuration is inspected
**When** targets, policies, timeouts, retries, circuit breakers, app-health enablement/path, placement/scheduler requirements, and workload bindings are compared with the runtime model
**Then** named resources use the approved policies and `/alive` contract without creating an anonymous operational surface
**And** absent, orphaned, duplicate, misspelled, or unused policy/target entries fail rather than becoming assumed protection.

**Given** a new workload, app ID, component, provider variant, topic, subscription, route, or operation is introduced
**When** the production topology changes
**Then** all affected component scopes, publishing/subscription scopes, subscriptions, ACL policies, resiliency targets, deployment bindings, documentation, and tests change in the same retained story
**And** a broad wildcard, default-open omission, placeholder, or copied local-development grant cannot substitute for named production authorization.

**Given** every production and AppHost DAPR `Configuration`, including the `eventstore`, `eventstore-admin`, `tenants`, and `sample` access-control files
**When** a peer app ID invokes a receiver's subscription routes, `/dapr/subscribe`, `/dapr/config`, actor routes, or actor methods through service invocation
**Then** the receiving policy denies it: no `/**` or other wildcard grant covers a channel-only route or actor method, and each allowed operation is an exact path and verb
**And** a regression test proves a denied peer cannot reach those routes (the ACL half of Story 5.5 review deferral D-2).

**Given** the question whether the profile restricts actor invocation and channel-only routes to their hosting app ID
**When** it is qualified on the Story 3.21 candidate runtime
**Then** the result is recorded as a Story 3.17 inventory row, with exact runtime and component versions and observed evidence
**And** until that row proves runtime-enforced per-actor-type denial, Story 5.7 enforces signed, allow-listed asymmetric actor execution contexts (AD-28, `[ADOPTED]`) using dedicated OpenBao keypairs owned by Story 7.6.

**Given** Story 5.7 completion is requested
**When** structured validation parses all production DAPR YAML variants and exercises representative allowed and denied service-invocation, state-store, publish, subscribe, dead-letter, and app-health paths
**Then** effective runtime observations agree with the approved production matrix and failures identify the exact file/resource/field without leaking secrets
**And** the story claims neither AppHost parity closure before Story 5.8 nor OpenBao/secret-retrieval completion before Story 7.6.

### Story 5.8: Runtime Topology Drift Tests

As a quality maintainer,
I want exact topology drift tests over modeled, configured, and running resources,
So that stale AppHost, YAML, ACL, component, topic, or sidecar assumptions fail before release.

**Requirements coverage:** Primary ownership of the topology-verification slice of FR32, NFR2, NFR16, and NFR17.

**Architecture constraints:** AD-9 and AD-12. Static comparison and production-equivalent runtime evidence are both required; HTTP success and mocks are supporting signals, not proof of component identity, tenant isolation, or access denial.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**UX coverage:** No new screen implementation. The same canonical topology identities and evidence states used by the gate feed Admin topology/health semantics; absent or contradictory runtime evidence maps to unknown/degraded/unavailable rather than a fabricated healthy state.

**Dependencies:** Completed implementation contracts from Stories 5.6 and 5.7. Story 5.8 verifies those two slices without changing their ownership or claiming Story 7.6 OpenBao completion.

**Owner / review boundary:** Amelia (Developer) owns executable drift automation; Murat (Test Architect) reviews production-path evidence and negative-fixture completeness.

**Current reconciliation:** Story 5.8 remains backlog. AppHost model tests and structured local/production YAML tests exist, but they are separate assertions and some preserve known divergence—for example, production tests explicitly expect no Admin Server inbound policy while AppHost routes Admin UI through that DAPR app ID. The dedicated integration workflow proves other live-sidecar behavior but does not yet retain the exact AppHost/YAML/sidecar topology matrix required here.

**Acceptance Criteria:**

**Given** the AppHost distributed-application model and every supported production DAPR template set are loaded
**When** a canonical normalized topology projection is derived from each source
**Then** workload/resource names, app IDs, receiving sidecars, callers, component paths/types/versions, component references/scopes, physical-target identities, value-free principal references, reader bindings, mandatory conflict-guard mode and qualified SDK/runtime/component versions, guarded-initialization/restore compatibility, key-prefix posture, topics, subscriptions, routes, dead-letter topics, ACL operations, resiliency targets, health paths, and placement/scheduler arguments compare as exact typed mappings
**And** documented environment-specific differences are represented as explicit bounded exceptions with owner and rationale rather than ignored fields.

**Given** the normalized projections contain a missing, extra, duplicate, conflicting, placeholder, default-open, unbound, or differently cased identity
**When** the deterministic drift suite runs
**Then** it fails with the exact source, resource, field, expected value/set, and observed value/set
**And** fixtures prove every high-risk mapping class can fail independently without relying on comments, text substring matching, or test data copied from the implementation under test.

**Given** the dedicated DAPR/Aspire integration lane starts its enumerated high-risk topology
**When** runtime evidence is collected
**Then** actual sidecar process arguments/annotations, DAPR app IDs and runtime versions, loaded component/config identities, app-health path, component metadata, and subscription inventory match the canonical projection
**And** an intended YAML file that was not loaded, a generated fallback, an unexpected component, or a wrong receiving config fails the lane even if every application process starts.

**Given** representative allowed and denied workloads exercise state, service invocation, publish, subscribe, projection callback, dead-letter, and health paths
**When** the running topology handles those requests
**Then** authorized operations reach the intended app/component/topic while unauthorized, wrong-tenant, wrong-app, wrong-verb, wrong-topic, component-isolated, and absent-credential operations perform zero protected downstream work
**And** state-store keys/end state, broker/subscription observations, callback/freshness state, and sidecar denial evidence—not only status codes—prove the result.

**Given** a backend/provider production variant is supported
**When** the parity suite evaluates it
**Then** all provider-neutral identities and security invariants are identical while only the explicitly provider-owned metadata varies
**And** an unexecuted or unavailable provider/runtime lane is reported unproven rather than passed, skipped into closure, or inferred from another provider.

**Given** evidence is retained from the runtime lane
**When** it is uploaded or reviewed
**Then** it binds source revision, AppHost/model identity, exact YAML file digests, DAPR/runtime identity, command/test results, normalized mappings, runtime observations, limitations, and timestamps
**And** paths, tokens, credentials, connection strings, raw protected payloads, and tenant inventories are sanitized before hashing and publication.

**Given** Story 5.8 completion is requested
**When** AppHost tests, structured local/production YAML comparison, adversarial drift fixtures, the production-equivalent DAPR/Aspire lane, full affected regression suites, and Release build run
**Then** all configured and observed mappings agree with no unexpected skip or warning regression
**And** documentation-only assertions, mock component calls, self-reported pass flags, or current Admin UI rendering cannot close runtime parity.

**Shared-host reconciliation (2026-10-20):** Story 5.8's exact typed comparison joins EventStore-owned contracts, Platform's shared model/rendered deployment and actual loaded sidecars. EventStore AppHost fixtures remain supporting repository evidence; Platform tests consume its runner-owned descriptor without starting another AppHost. No candidate or environment-specific difference may silently widen production grants.

### Story 5.9: Deployment And Operator Documentation Alignment

As an operator,
I want deployment and troubleshooting guidance to name the exact topology that code and tests enforce,
So that runbooks do not direct me toward stale app IDs, components, topics, ACLs, secret paths, or health assumptions.

**Requirements coverage:** Primary ownership of the operator-documentation slice of FR32 and supporting NFR17 topology/readiness guidance.

**Architecture constraints:** AD-9, AD-10, AD-16, and AD-24. Documentation describes verified executable topology and explicit limitations; it cannot create capability, weaken deny-by-default behavior, or present a nonconforming secret/runtime profile as production-ready.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**UX coverage:** This story directly owns the operator information experience: scannable environment-specific inventories, safe copyable commands, prerequisites before mutations, expected success/denial evidence, rollback or recovery direction, and concise failure classifications without secret values or hidden tenant inventories.

**Dependencies:** Stories 5.6–5.8 must first establish and verify the runtime topology. Story 7.6 remains the executable OpenBao implementation/evidence owner; this story documents its current availability truthfully and never marks it complete by prose.

**Owner / review boundary:** Paige (Technical Writer) owns operator clarity and path/link correctness; Winston (Architect) reviews topology and security accuracy.

**Current reconciliation:** Story 5.9 remains backlog. `deploy/README.md` contains useful deployment guidance but conflicts with current architecture and modeled topology: its comparison table says every production component is scoped only to `eventstore`; it recommends Kubernetes Secrets/Azure Key Vault instead of the adopted OpenBao/DAPR secret contract; it describes ACA paths without the AD-24 nonconformance limitation; and its generated-service/sidecar examples do not consistently include the Admin UI and other approved resource relationships.

**Acceptance Criteria:**

**Given** Stories 5.6–5.8 produce the approved normalized topology and retained runtime evidence
**When** deployment and operator documentation is updated
**Then** every component/config path, resource name, app ID, caller relationship, sidecar, component scope, topic/subscription/dead-letter route, key-prefix posture, resiliency target, placement/scheduler input, health path, and ACL policy named by the docs matches the verified artifacts
**And** the source/test/evidence path that owns each non-obvious invariant is linked without copying a second contradictory authority into prose.

**Given** local development, Docker Compose, Kubernetes, Azure Container Apps, source-debug, package/publish, and optional sample/test resources differ
**When** an operator selects a profile
**Then** prerequisites, supported status, exact included resources, DAPR runtime/version posture, app ports/IDs, component/config mounting or annotations, authentication authority, and known exclusions are explicit for that profile
**And** local-only allow-by-default or development credentials, generated publisher limitations, and nonconforming production targets are visually and textually distinguished from approved production behavior.

**Given** the adopted OpenBao architecture exists while Story 7.6 is incomplete
**When** secret setup and production readiness are documented
**Then** the docs name the canonical `openbao` target, default-deny application secret scopes, bootstrap-only credential boundary, TLS requirement, and current implementation/evidence status without claiming availability
**And** direct environment connection strings, general Kubernetes Secret storage, Azure Key Vault application SDK use, or ACA managed-DAPR substitution are not recommended as AD-24-conforming production alternatives.

**Given** an operator follows component, ACL, pub/sub, subscription, resiliency, or workload-addition guidance
**When** they make a topology change
**Then** the runbook requires the complete same-slice update set from Story 5.7, names the exact validation gates from Story 5.8, and warns against unresolved placeholders, default-open omissions, broad wildcards, mutable images, and copied development grants
**And** no instruction authorizes a destructive apply, deployment, secret creation, or publication without the normal environment/change authority.

**Given** an operator validates a running deployment or investigates a failure
**When** they execute the documented checks
**Then** the runbook distinguishes process readiness, sidecar health, component load, state access, publish/subscription/dead-letter delivery, service-invocation ACL denial, application-credential denial, and Admin topology evidence
**And** expected outputs are bounded and support-safe, with redaction guidance for tokens, connection strings, paths, raw payloads, protected identifiers, and tenant/topic inventories before sharing evidence.

**Given** documentation validation runs
**When** tracked links, file paths, app/resource/component identifiers, environment variables, commands, versions, and topology-table values are checked against their structured owners
**Then** stale, missing, renamed, extra, duplicated, or contradictory references fail with the document location and expected identity
**And** generated examples or diagrams are validated or explicitly labeled illustrative rather than accepted as executable configuration.

**Given** Story 5.9 completion is requested
**When** documentation lint, link/path/identifier checks, structured topology comparison, command syntax validation, security review, and representative operator walkthroughs pass
**Then** the docs accurately describe the completed 5.6–5.8 behavior and every retained limitation
**And** no runtime, YAML, test, application, release, deployment, or Story 7.6 status change is hidden in this documentation-only child.

#### Audit acceptance additions (2026-11-20)

- Correct the subscriber example in `deploy/README.md` and align it with the event-envelope guide and Story 7.1. Show a consumer deduplicating within its subscription on the received CloudEvents `(source, id)`. The publisher puts the persisted event `MessageId` in `id`. Demonstrate two aggregates with the same correlation ID and sequence and one redelivery. This guidance can ship before the full topology walkthrough.
- Replace the README's blanket backend-swap claim with the Dapr contract, the named profile tested and its limits. Distinguish Redis development evidence, configured templates, target-specific qualification and production approval. Link to the existing broker ordering/partition/session limitations and restore requirements. Reconcile claims against the results accepted under Stories 3.21, 7.22 and 3.19 before upgrading any label.
- Correct the broken sample and workflow-badge targets, reconcile the four documented Dapr pin mismatches with their owning manifests, and run docs lint, version checks and link checks with a supported Lychee version. Record any separately owned external link failures with the affected page and owner. Story 7.13 owns how CI reports these results.

### Story 5.10: Reserved System Tenant Provisioning Guard

As a platform security owner,
I want user-controlled tenant provisioning to reject the reserved `system` identity,
So that managed tenants cannot collide with platform-owned scope.

**Requirements coverage:** Primary ownership of NFR2's reserved-tenant provisioning rule.

**Architecture constraints:** AD-10 and the platform identity convention. The guard applies to user-controlled managed-tenant creation before side effects; it does not rename, expose, or disable legitimate platform-owned `system` identities used for internal Tenants/global-administrator routing.

**UX coverage:** The Create Tenant dialog performs the same reserved-name check as a convenience, shows concise inline Fluent validation, associates the error with the tenant-ID input, and returns focus there. It neither submits the request nor confirms whether any `system` tenant/resource exists; server-side validation remains authoritative for every client.

**Dependencies:** Story 5.2's authenticated Admin boundary and tenant-filter contract. No topology or later Admin UI migration story may substitute for the authoritative provisioning guard.

**Owner / review boundary:** Amelia (Developer) owns the implementation; Winston (Architect) reviews the managed-versus-platform tenant identity boundary, and Murat (Test Architect) reviews zero-state/zero-downstream evidence.

**Current reconciliation:** Story 5.10 remains backlog. `system` is intentionally the platform `TenantIdentity.DefaultTenantId`, but `CreateTenantRequest`, `AdminTenantsController`, `DaprTenantCommandService`, and the Admin UI creation form currently contain no reserved-name guard; the lowercase identifier passes their visible syntax rules and is submitted as a normal `CreateTenant` command.

**Acceptance Criteria:**

**Given** a user-controlled managed-tenant identifier otherwise passes the canonical syntax contract
**When** the provisioning boundary applies the platform's single documented tenant normalization and the result equals `system`
**Then** creation is rejected with one stable support-safe validation code and field association before command construction/submission
**And** the response does not reveal whether a tenant, actor, route, platform aggregate, user, topic, or configuration with that identity exists.

**Given** Admin UI, Admin API, CLI/MCP, generated REST, or another supported user-facing adapter can initiate tenant provisioning
**When** its current entry-point inventory is reviewed
**Then** every available entry point invokes the same semantic guard before EventStore/domain submission, unavailable entry points remain unavailable, and the authoritative server boundary rejects clients that omit local validation
**And** duplicated UI-only string checks or documentation warnings cannot satisfy the story.

**Given** the reserved-name rejection occurs
**When** application interactions and durable infrastructure are inspected
**Then** no command/admission request, domain-service invocation, actor activation, tenant event/record/read model, state key, snapshot, status/archive, publication index, pub/sub topic/message, Admin audit mutation, deployment/configuration mutation, or SignalR notification is created
**And** persisted before/after evidence—not only mock call counts or an HTTP error—proves zero state and zero downstream effects.

**Given** exact `system`, every normalization-equivalent input admitted by an outer transport, invalid syntax variants, and nearby valid identifiers such as `system-1` and `systemic` are exercised
**When** canonicalization and validation run in every available provisioning adapter
**Then** every admitted reserved equivalent receives the same safe rejection, invalid syntax retains its existing validation classification, and valid nearby identifiers continue through the unchanged provisioning contract
**And** Unicode, casing, whitespace, encoding, duplicate-field, or serialization tricks cannot bypass or broaden the reserved-name comparison.

**Given** legitimate platform bootstrap and internal routing use `system` as the platform tenant partition
**When** the new guard is active
**Then** those explicitly platform-owned operations continue to use their existing trusted contracts and cannot be reached through the managed-tenant provisioning API
**And** the exception is type/operation-bound rather than a caller flag, role, route string, or general bypass that could authorize user creation.

**Given** the user enters a reserved identifier in the Create Tenant dialog
**When** they leave the field or attempt confirmation
**Then** an accessible inline error explains that the identifier cannot be used, the action remains disabled or is refused, focus returns to the tenant-ID control, and no API request is sent
**And** raw server details, internal platform purpose, hidden resource existence, or a false success toast is never displayed.

**Given** Story 5.10 completion is requested
**When** boundary unit tests, controller/adapter integration tests, UI validation/accessibility tests, valid-neighbor regressions, platform-bootstrap regressions, and persisted zero-effect production-path tests run
**Then** the reserved name fails closed across the complete available provisioning inventory while platform-owned `system` behavior remains intact
**And** all affected Admin, EventStore, Tenants consumer/source-mode where applicable, UI, integration, and Release gates pass with exact results.

### Story 5.11: Shared Versioned JWT Contract And All-Host Conformance

As a security owner,
I want every externally reachable or JWT-binding host to consume one versioned JWT contract,
So that no host validates tokens with a weaker, hand-rolled subset.

**Requirements coverage:** Primary OR23, gate G-AUTH-HOSTS, and NFR3's all-host conformance slice. Supporting: Story 5.3, which remains `done` for its bound hosts.

**Architecture constraints:** AD-10 and AD-28.

**Dependencies.** Story 5.3 and owner authorization for corrective work under G-AUTH-HOSTS, recorded in the owning spec under AD-12. The Tenants owner controls changes in the Tenants repository.

**Acceptance Criteria:**

**Given** one versioned JWT contract with a fingerprint
**When** EventStore, Admin, Sample, Tenants, and generated-host fixtures start
**Then** each consumes that contract and reports its fingerprint
**And** the Tenants API uses the shared contract in every supported mode and supplies a fingerprint and negative-test results for each mode.

**Given** the host inventory
**When** the conformance test runs
**Then** it enumerates every externally reachable or JWT-binding host, including hosts added later
**And** any host that does not consume the contract fails the test.

**Given** each conforming host
**When** negative tests run
**Then** Production, break-glass, algorithm, issuer, audience, signature, lifetime, role, and tenant violations are rejected
**And** the story binds the exact release evidence, and approval uses the G-HIGH-RISK Assurance Control at its computed level.

**Current reconciliation (2026-11-20).** Story 5.11 remains in backlog. The Tenants Production API uses the shared validation and configuration methods. Its non-Production path still binds bearer options locally. PRD G-AUTH-HOSTS identifies the reviewed Tenants revision and the all-host fingerprint, discovery, release and approval evidence still due.

### Story 5.12: Route And Idempotency Catalog Schema, Codec, And Envelope

As a platform maintainer,
I want one versioned `Contracts` schema and canonical codec for the deployable route and idempotency catalog envelope,
So that declared executable targets and policies share deterministic bytes that downstream boundary work and later runtime activation can consume.

**Requirements coverage:** Supporting FR12, FR15, FR27, FR32, NFR2, and NFR12. No primary FR or NFR claim. Owns schema, codec, validator, declared Development/test envelope construction and declared-target parity for the architecture gate row "Canonical routing/idempotency catalog envelope"; Story 5.13 owns runtime enforcement, exhaustive runtime parity and activation.

**Architecture constraints:** AD-33 (`Contracts` owns the schema and codec), AD-25 (idempotency facet), AD-9, AD-17, and AD-27.

**Dependencies:** The owner’s scoped authorization recorded in the owning spec under AD-12 for gates G-TENANT and G-STATUS-ID, whose owning Stories 2.14 and 2.15 consume the accepted declaration/schema/codec delivery, subject to remaining package, migration, compatibility and assurance gates. The Platform deployment owner owns the signed or content-bound production instance. The owner-resolved fields include each command's MessageId version/declaration digest, the platform-operation namespace and required human permission, and the target hop's credential kind/operation; Contracts owns identifiers and ServiceDefaults retains authentication and compatible forwarding constants. Package/validation delivery remains open; no runtime authority or automatic downstream unblocking follows from construction.

**Acceptance Criteria:**

**Given** `Hexalith.EventStore.Contracts`
**When** the catalog schema and codec are added
**Then** the schema is versioned, and the codec produces canonical UTF-8 bytes whose SHA-256 is the root digest, with stable route-entry IDs joining the route facet and the AD-25 idempotency facet under one root digest and generation
**And** decoding and re-encoding any valid envelope reproduces its bytes exactly, while unknown fields, unsupported versions, and non-canonical bytes are rejected.

**Given** an envelope
**When** the validator bound by this story runs
**Then** every command and query maps by `(Domain, MessageType)`, and every projection by `(Domain, ProjectionType)`, to exactly one app ID, method, and contract version, and every idempotency entry binds the AD-25 fields
**And** a duplicate, missing, or ambiguous key, an undeclared fallback, a runtime override outside Development, or a route/facet digest mismatch fails with the entry ID and field.

**Given** the repository's `Contracts` route declarations
**When** `deploy/dapr/eventstore-routing-catalog.json` is generated for the Development/test profile
**Then** repeated generation produces the retained canonical bytes after checking compiled aggregate inventories, policies, packaged capability declarations, configuration and declared resolver targets, and exact-byte checking rejects drift
**And** Tenants executable query-handler registration parity is independently proven by `Hexalith.Tenants.IntegrationTests`' existing `DomainServiceEndpointsTests.RegisteredQueryInstancesMatchEveryPackagedDeclaration` and missing-registration controls; construction consumes `TenantCatalogCapabilities` and does not load or inspect that executable host on each generation. Successful declaration generation/checking leaves runtime certification, secret availability and activation unverified.

**Given** the current open query/projection/actor fallback or unavailable handler metadata
**When** strict runtime completeness is checked
**Then** it remains rejected through the retained completeness path and actual gateway fallback probes
**And** Story 5.13 owns closing runtime enforcement/exhaustive parity and activation; declaration success grants no runtime or production readiness.

**Given** the validator's rejection paths
**When** its tests run
**Then** each rejection is proven by a checked-in negative fixture observed failing beside a positive control
**And** no guard is green by construction.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 1). The schema, codec, and envelope file are absent.

**Current reconciliation (2026-10-27):** In-progress. The 29-route declared Development inventory and 17 command policies are constructed from compiled owners. Declaration delivery and strict runtime certification are separate under the owner-approved amendment; the strict check remains rejected. Package/validation delivery gates remain open, and the amendment does not complete the parent story or change downstream statuses. The 2026-10-07 reconciliation above is historical.

### Story 5.13: Route Catalog Activation And Topology Binding

As a deployment owner,
I want every required host to load and validate one catalog generation before it is committed, and to roll back as a unit,
So that the gateway, admission, dispatchers, AppHost, and deployment ACLs can never route the same message differently.

**Requirements coverage:** Supporting FR27, FR32, and NFR17. No primary FR or NFR claim. Owns runtime catalog authority, rejection of undeclared runtime targets, exhaustive runtime parity and activation for the architecture gate row "Canonical routing/idempotency catalog envelope".

**Architecture constraints:** AD-33 (activation), AD-9, AD-12, AD-25, and AD-26 (production proof mechanics; the target stays `[ASSUMPTION]`).

**Dependencies:** Story 5.12; Stories 5.6 and 5.7 for the AppHost and production ACL models it compares; the owner’s scoped authorization recorded in the owning spec under AD-12 for gate G-PUBLICATION-AUTH. Signing the production instance belongs to the Platform deployment owner and the Story 3.19 issue step.

**Acceptance Criteria:**

**Given** a new catalog generation
**When** it is activated
**Then** activation runs prepare, ready, and commit: every required host loads and validates the same root and facet digests before the deployment owner commits, and any failure rolls back to the prior complete generation
**And** a duplicate, missing, or ambiguous entry, unsupported override, partial generation, signature or trust failure, or fingerprint mismatch fails readiness on every host.

**Given** the AppHost, deployment ACLs, gateway, every generated API host enumerated by the AD-26 profile, admission, and domain and projection dispatchers
**When** exhaustive runtime parity and the topology check run
**Then** every required host agrees on declared targets and the activated root/facet digests
**And** undeclared query, projection or actor targets, caller-supplied target overrides outside the catalog, or an undeclared ACL operation/app ID fail readiness before downstream dispatch.

**Given** readiness has already succeeded for the committed generation
**When** a request names an undeclared query, projection or actor target or supplies a target override outside that catalog
**Then** the request itself is rejected before any downstream domain, projection or actor invocation
**And** rejection does not depend on a later readiness or topology check.

**Given** unavailable handler metadata, including a missing entry, metadata-read failure or cached absence for a declared handler query, or a stale positive handler-capability cache from another generation
**When** runtime routing and readiness are qualified through generation prepare, commit and rollback
**Then** dispatch uses the committed generation's declared target or the request is rejected before another target is invoked; a stale positive cache cannot revive a target from a prior or rolled-back generation
**And** no silent actor/projection fallback is permitted; tests prove these cache/outage cases beside healthy-metadata controls, preserve the actual fallback probes, and establish cross-host generation/target agreement rather than relying only on a query-name allowlist.

**Given** a multi-host drill on the production-equivalent profile
**When** a host fails during prepare, during ready, and after commit
**Then** the generation each host serves is read back through its Dapr path, and no host serves a mixed or partial generation
**And** the evidence binds the root digest, the host set, and the drill results.

**Given** no activated production instance
**When** production readiness is evaluated
**Then** it fails
**And** the activated root digest is the only catalog identity the Story 3.19 profile may bind.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 1).

**Owner scope amendment (2026-10-27):** Runtime enforcement, exhaustive parity, metadata-outage target stability or rejection and cross-host agreement belong here alongside activation. Story 5.12 declaration checks may pass independently while its retained strict runtime gate rejects the current fallback. This planning amendment changes no runtime, dependency, deployment, readiness or story status.

### Story 5.14: Authenticated Fallback And Dapr Framework-Route Protection On Every HTTP Host

As a security owner,
I want every HTTP host to deny any endpoint that names no policy, and the Dapr framework and Operations routes to require the right credential,
So that endpoint mapping order, peer invocation, or a forged caller header can never expose a host.

**Requirements coverage:** Primary NFR1's AD-16 authenticated-fallback and Dapr framework-route slice. Supporting FR26, FR28, and FR34.

**Architecture constraints:** AD-16, AD-28, AD-10, AD-29, and AD-31.

**Dependencies:** Story 5.3 (probe anonymity); Story 5.5 (sidecar-channel policy and workload assertions); the owner’s scoped authorization recorded in the owning spec under AD-12 for gate G-AUTH-HOSTS. Tenants hosts land in the Tenants repository under its owner, as in Story 5.11. PRD NFR1 already permits the explicitly enumerated, data-free UI-host asset/callback exception class; AD-16 is reconciled to it in the same planning change. Interactive UI-host conformance requires exact endpoint inventories and real-host tests under that contract. These hosts remain outside the canonical MVP production profile until human login exists. Tenants changes remain with its repository owner. Story 7.1 keeps Operations delivery, capture, and acknowledgement semantics; this story owns only the authentication and authorization of the Operations endpoints.

**Acceptance Criteria:**

**Given** the EventStore gateway, Admin Server Host, Sample API and generated-host fixtures, Operations, DomainService SDK hosts, and the Tenants hosts
**When** endpoint metadata is enumerated
**Then** each host configures an authenticated fallback that denies any endpoint without a named policy, every endpoint names its policy and authentication scheme, and `AllowAnonymous` is limited to the exact NFR1/AD-16 exceptions for that host type: support-safe probes, plus explicitly enumerated data-free static framework assets and authentication-protocol callbacks on interactive UI hosts only
**And** the sidecar-channel scheme never satisfies the fallback, and an endpoint-metadata test fails on any unexpected anonymous or unnamed endpoint, including endpoints added later.

**Given** the gateway and Operations map `MapSubscribeHandler` and `MapActorsHandlers`
**When** a request reaches those routes without the receiver's app-channel token
**Then** it is denied before actor activation or subscription handling, and no actor state change is observed
**And** those routes carry the explicit sidecar-channel policy the DomainService SDK already applies (closes Story 5.5 review deferral D-1).

**Given** the Operations dead-letter list and action endpoints
**When** a request arrives
**Then** authorization validates the credential the route admits (the human bearer relayed by Admin Server, validated through the shared JWT contract, or a workload assertion) and preserves AD-29 attribution
**And** the caller app ID can only deny, and a missing, unvalidated, or mismatched credential is rejected before any list, replay, or skip effect.

**Given** the interactive UI hosts
**When** endpoint metadata and real host pipelines are evaluated
**Then** only explicitly enumerated NFR1-compliant probe, static-framework-asset and authentication-protocol-callback endpoints may be anonymous; all protected UI, API and tenant/operational/user-data surfaces retain authorization
**And** unexpected anonymous metadata, unnamed policies, prefix/wildcard exemptions and cross-host leakage fail conformance; valid lawful controls remain functional, and missing human login or unqualified exception inventories cannot confer UI production eligibility or parent-story completion.

**Given** completion is requested
**When** forged-header, peer-invocation, missing-credential, and wrong-credential suites run against real host pipelines
**Then** every denial shows zero downstream execution and unchanged persisted state
**And** valid sidecar deliveries, actor callbacks, and probes still work.

**Current reconciliation (2026-11-09):** In progress, matching the owning spec and tracker. The EventStore-owned host-security milestone is recorded as implemented; parent completion, actor-context/protocol qualification, resumable audit, cross-owner and UI conformance remain pending. Earlier descriptions are historical and do not negate the implemented milestone or establish a new test result.

### Story 5.15: Isolate Tenant And Global Admin Storage Indexes

As a tenant administrator, I want storage totals, hot streams and policy or job listings that can only be read from my authorized scope.

**Requirements coverage:** Supports FR26-C2, NFR2 and NFR16. Story 5.2 owns endpoint authorization. This story owns the index readers, writers and upgrade path behind those endpoints.

#### Acceptance criteria

- Inventory all storage index families using the global `all` suffix, including overview, optional stream count, hot streams, compaction jobs and snapshot policies. Make global and canonical-tenant keys disjoint under a versioned namespace across readers and writers. Keep `all` a valid tenant. A tenant read must reject data whose scope cannot be established, including inconsistent rows or totals.
- Contain the legacy collision before cutover. For tenant `all`, never fall back to the ambiguous legacy bucket. Withhold unverifiable data using the existing unavailable or missing-evidence contract. Document reader/writer rollout order, how mixed versions are constrained and how rollback keeps the unsafe legacy read disabled.
- Rebuild ambiguous derived values from authoritative tenant-scoped sources through supported Dapr paths. Re-running or resuming after interruption must produce the same totals and rows. If a family has no authoritative source, expose its unavailable state and record how it can be repopulated. Do not copy the ambiguous bucket into either scope.
- Seed two tenants including `all`, issue scoped and authorized global requests through Admin, and inspect persisted index keys and returned rows/totals. Repeat with poisoned legacy data, missing versioned data and an interrupted migration. Verify exact per-tenant counts and the global union without double counting.
- **Admin correlation-ID hardening (`2026-11-29` reconciliation, AD-32):** Fix `Admin.Server.Host` `CorrelationIdMiddleware` so valid non-GUID correlation IDs (including ULIDs per AD-32) are preserved instead of rejected/replaced by `Guid.TryParse` (remaining defect tracked here after Story 5.4 closed `done`).

<!-- Epic 5 story set confirmed complete for planning. -->

## Epic 6: Long-Lived Streams Remain Efficient and Evolvable

Platform users can operate long-lived streams with bounded snapshot and projection cost, sequence-safe projection updates, event schema versioning/upcasting, validated event metadata, and cancellation-aware processing seams.

**Delivery accounting:** Stories 6.1, 6.3, and 6.5 are architecture/readiness enablers that authorize their paired implementations but do not count as delivered runtime capability. Stories 6.2, 6.4, and 6.6 are the runtime outcomes; all three must complete before Epic 6 may claim delivered runtime value.

### Story 6.1: Folded Snapshot Frozen Spec

As a platform architect,
I want folded snapshot behavior frozen in an approved specification before implementation,
So that snapshot cost becomes bounded without silently changing recovery, compatibility, or protected-data semantics.

**Requirements coverage:** Primary ownership of FR33's folded-snapshot specification gate; supporting NFR8 bounded-cost and NFR12 compatibility planning. This enabler does not deliver either runtime outcome.

**Architecture constraints:** AD-5, AD-6, AD-12, and AD-13. `AggregateActor` remains the sole snapshot-mutation coordinator, the existing stable event stream remains replay authority, and Story 6.2 cannot start without the named approved artifact.

**UX coverage:** No direct UI implementation. The specification defines the support-safe snapshot evidence exposed to Storage & Snapshots: sequence/freshness, state availability, bounded size, protection/readability, and failure classification without raw folded state, event payloads, secrets, stack traces, or false completion claims.

**Dependencies:** Existing snapshot, payload-protection, manual reconstruction, event-read, and actor-commit contracts. No dependency on post-MVP Epic 8; current no-op/legacy protection behavior must remain valid for the MVP.

**Classification:** Architecture/readiness gate. Completion authorizes Story 6.2 to start but does not count as runtime implementation progress.

**Current reconciliation (2026-10-08):** Story 6.1 is **done** for its specification gate. Review patch P-D1 refreshed the canonical `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` inventory at inspected baseline `7d76df4981fb070c4d84d817bf6fc800f27d0adb`; the current review corrections are complete. Jérôme Piquot (`jpiquot`), as `architecture_owner` and `eventstore_owner`, explicitly approved normative SHA-256 `a4ca9686628b284fb74da931e8cfb1466e80de45fd3d4e89a3c62358a4498ca5` and `MaxSnapshotEnvelopeOverheadBytes` = **4096** on 2026-10-08, authorized Story 6.2 within the approved sections, and approved completion-record reconciliation. The canonical artifact, `spec-6-1`, tracker, and PRD now bind that approval. The 2026-09-08 approval and 2026-10-07 in-progress reconciliation are historical; this completion delivers no runtime capability or general readiness authority.

**Acceptance Criteria:**

**Given** current automatic and manual snapshot paths are inventoried
**When** the folded-snapshot specification is written
**Then** it identifies every producer, reader, overwrite path, key, record/envelope field, serializer, protection hook, commit boundary, failure path, operator surface, and test seam
**And** it explicitly records where `DomainServiceCurrentState`, prior snapshots, tail events, manual `/replay-state` reconstruction, and `SnapshotRecord` currently diverge.

**Given** a target automatic snapshot is defined
**When** its persisted payload contract is frozen
**Then** the snapshot contains only the aggregate's folded state at one exact sequence plus the minimal versioned envelope/protection metadata needed to validate and read it
**And** it contains no event-history collection, `DomainServiceCurrentState`, replay timeline, nested prior snapshot, command/result payload, publication state, or mutable runtime object graph.

**Given** bounded snapshot cost must be objectively testable
**When** the byte model is specified
**Then** the artifact defines the canonical serialized byte measurements for folded-state payload and full persisted snapshot, selects a numeric `MaxSnapshotEnvelopeOverheadBytes`, and states which serializer/schema/protection modes the limit covers
**And** it requires identical folded-state bytes for identical state under the same schema/serializer regardless of source event count and `snapshot size <= folded-state size + MaxSnapshotEnvelopeOverheadBytes`.

**Given** snapshot creation occurs around a command that adds events
**When** sequence and atomicity behavior is specified
**Then** the folded state's exact covered sequence, event-tail boundary, snapshot key/overwrite semantics, actor fence, state-manager staging order, `SaveStateAsync` ownership, and advisory-versus-fail-closed failures are unambiguous
**And** no snapshot may claim events that are absent, omit events at or below its sequence, commit outside the owning actor batch, or become authority for an uncommitted append.

**Given** an aggregate is rehydrated from a folded snapshot and later events
**When** replay, absent, legacy, corrupt, provider-opaque, unreadable-protected, cancelled, and infrastructure-failure paths are specified
**Then** the resulting state and sequence must equal canonical full replay for the same event prefix, with explicit safe fallback/deletion/retention behavior for each typed condition
**And** legacy snapshots remain readable or safely bypassed under a named migration policy without deleting audit-relevant protected data or presenting partial state as authoritative.

**Given** manual snapshot creation already uses aggregate reconstruction
**When** automatic folding is designed
**Then** the spec either reuses the same canonical replay/apply contract or documents one byte- and state-equivalent shared abstraction, its domain-service boundary, cancellation behavior, and error taxonomy
**And** it forbids two independently evolving fold algorithms or a manual-only correctness path that automatic snapshots bypass.

**Given** snapshot persistence crosses payload-protection, retention, erasure, backup, and operator boundaries
**When** security and lifecycle effects are reviewed
**Then** plaintext/protected storage boundaries, metadata compatibility, unreadable outcomes, retention and backup implications, current crypto-shred limits, logging/redaction, and Epic 8 non-dependency are explicit
**And** the specification neither exposes raw state nor claims physical erasure, production key custody, or post-MVP protection capability that is not implemented.

**Given** the proposed format or migration could affect public/package contracts
**When** compatibility is analyzed
**Then** additive versus breaking changes, schema/version negotiation, rolling-upgrade and mixed-history behavior, downgrade/rollback limits, legacy writers/readers, and provider portability are recorded with rejected alternatives and open decisions
**And** no unresolved format, byte-bound, replay, protection, or migration decision may be deferred into Story 6.2.

**Given** Story 6.1 completion is requested
**When** `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` is reviewed
**Then** it records the exact accepted scope, design/version or content digest, numeric overhead bound, invariants, migration posture, validation matrix, rejected alternatives, open decisions, named approver, approval date, and explicit authorization for Story 6.2
**And** missing, stale, self-declared, conditional, or scope-mismatched approval keeps Story 6.1 backlog and Story 6.2 unauthorized.

### Story 6.2: Folded Snapshot Implementation

As an operator of long-lived streams,
I want automatic and manual snapshots to persist bounded folded aggregate state,
So that snapshot storage and rehydration cost do not grow with accumulated event history.

**Requirements coverage:** Primary ownership of FR33's folded-snapshot runtime slice and NFR8's snapshot bounded-cost outcome; supporting NFR12 compatibility.

**Architecture constraints:** AD-5, AD-6, AD-12, and AD-13. Implementation conforms exactly to the approved Story 6.1 specification; `AggregateActor` retains mutation/commit ownership and canonical event replay remains the correctness oracle.

**UX coverage:** Storage & Snapshots surfaces may show support-safe folded snapshot sequence, size/bound status, age, protection/readability, and failure evidence. They do not render folded state or raw events, and accepted/manual snapshot initiation is not shown as successful until persisted readback confirms it.

**Dependencies:** Story 6.1 must be complete with a valid approval that explicitly authorizes this implementation. Current snapshot protection/readability, manual overwrite, actor fencing, and event replay contracts remain prerequisites rather than replaceable behavior.

**Current reconciliation (2026-10-08):** Story 6.2 remains **backlog**, with specification authorization from Story 6.1's named-owner approval of normative SHA-256 `a4ca9686628b284fb74da931e8cfb1466e80de45fd3d4e89a3c62358a4498ca5` and the **4096-byte** overhead bound on 2026-10-08. Implementation must conform exactly to the approved artifact's sections 2–17 and section 18 preflight/validation requirements; normative byte or design drift voids this authorization. Existing snapshot infrastructure, atomic staging, protection hooks, and manual reconstruction are reusable foundations. The automatic path still snapshots a history-bearing current-state object: the approved bound is a target contract, and the runtime bounded-cost outcome remains undelivered.

**Acceptance Criteria:**

**Given** Story 6.2 implementation preflight runs
**When** the Story 6.1 artifact and approval are inspected
**Then** `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` exists, its accepted version/content identity and named approval are valid, every required design decision is closed, and it explicitly authorizes Story 6.2
**And** implementation tasks and tests cite the exact approved sections they satisfy; drift or absent/stale approval stops work rather than selecting a local design.

**Given** a stream reaches its configured automatic snapshot threshold
**When** the owning actor stages the snapshot under a current execution fence
**Then** the persisted payload is the canonical folded aggregate state at the exact sequence selected by the approved spec, using its versioned envelope, serializer, key, and protection contract
**And** no prior snapshot object, replay/event collection, timeline, `DomainServiceCurrentState`, newly uncommitted state, or unrelated pipeline/publication content is embedded.

**Given** manual and automatic snapshot creation target the same aggregate event prefix
**When** each path folds state
**Then** both use the approved shared reconstruction/folding authority and produce semantically identical folded state and sequence evidence under the same schema/serializer
**And** either path's unsupported aggregate, partial replay, sequence mismatch, malformed response, or cancellation cannot write a snapshot or report completion.

**Given** a command stages events, metadata, publication recovery, pipeline state, and an eligible snapshot
**When** persistence succeeds, conflicts/retries, loses its fence, is cancelled, or fails before commit
**Then** the snapshot participates in the exact approved actor/state-manager atomicity boundary and is committed only with the event prefix it represents
**And** retries or failure cannot leave a future-sequence snapshot, history-bearing fallback, snapshot-only commit, or stale cached snapshot write.

**Given** an aggregate has an absent, current folded, legacy history-bearing, corrupt plaintext, provider-opaque, unreadable-protected, or older-version snapshot
**When** command-time and manual rehydration execute
**Then** each condition follows the approved migration/readability policy and reconstructed state equals full canonical replay for the same readable prefix
**And** protected unreadable evidence is retained, corrupt deletion is limited to the approved safe case, and partial or unknown state never reaches domain logic as authoritative.

**Given** equivalent aggregate state is produced after at least three snapshot intervals with materially different event counts
**When** canonical persisted bytes are measured using the approved schema, serializer, and protection-mode matrix
**Then** folded-state payload bytes are identical for identical state and every full snapshot satisfies `snapshot size <= folded-state payload size + MaxSnapshotEnvelopeOverheadBytes`
**And** structural inspection proves no event-history collection or nested prior snapshot is present and reports the exact payload/envelope byte counts.

**Given** legacy writers/readers or rolling mixed versions encounter the new snapshot format
**When** compatibility, rollback, and downgrade scenarios from the approved spec run
**Then** supported combinations rehydrate correctly and unsupported combinations fail or fall back exactly as specified without corrupting the event stream or overwriting the last usable snapshot
**And** public/package compatibility and provider-portable behavior remain within the approved boundary.

**Given** Admin or operator surfaces inspect snapshot state
**When** creation, readback, stale evidence, protection failure, corruption, or infrastructure unavailability occurs
**Then** they receive bounded typed status/size/sequence evidence and only show completion after persisted readback
**And** raw folded state, raw events, secrets, provider detail, stack traces, or unsupported crypto-shred claims are never exposed.

**Given** Story 6.2 completion is requested
**When** focused fold/byte/structure tests, automatic/manual parity, actor atomicity/conflict/cancellation, legacy/protected migration, production-path persisted replay-equivalence, Admin evidence, full Server regressions, and Release build run
**Then** all approved invariants pass with exact results under warnings-as-errors and no unexpected skips
**And** projection optimization, event upcasting, payload-protection engine work, or a changed snapshot design outside the approved Story 6.1 boundary is not introduced.

### Story 6.3: Projection Delivery Cost And Sequence Guard Spec

As a platform architect,
I want projection delivery cost and source-sequence behavior frozen in an approved specification,
So that long-stream optimizations cannot introduce out-of-order state regressions or weaken proven rebuild correctness.

**Requirements coverage:** Primary ownership of FR33's projection cost-and-sequence specification gate; supporting NFR8 bounded projection cost and NFR12 compatibility planning. This enabler does not deliver either runtime outcome.

**Architecture constraints:** AD-7, AD-8, AD-12, AD-13, and AD-20. The approved duplicate, gap, page-safety, staging, promotion, lifecycle, and replay-equivalence invariants from Stories 1.18 and 1.19 remain authoritative; Story 6.4 may optimize within them but cannot redefine or weaken them.

**UX coverage:** No direct UI implementation. The specification preserves truthful Projections lifecycle and provenance states and defines support-safe head/checkpoint, lag, delivery-mode, fallback, guard-rejection, and cost evidence. Optimization must never label a projection `Current` without authoritative production-path evidence or expose event/read-model payloads, secrets, provider detail, or stack traces.

**Dependencies:** Stories 1.18 and 1.19 and their approved production-path correctness evidence. Existing projection-scoped delivery state, EventStore message identity, checkpoints, lifecycle fences, rebuild staging, and bounded page contracts are foundations to preserve rather than alternate authorities.

**Classification:** Architecture/readiness gate. Completion authorizes Story 6.4 to start but does not count as runtime implementation progress.

**Current reconciliation (2026-10-15):** Story 6.3 is done for the specification gate. Jérôme Piquot (`jpiquot`), sole owner/contributor holding the Epic 6, architecture and Test owner roles for this approval, approved `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` version 1, normative SHA-256 `78e453a7af3daca5191731c2a6aff5e631db73d6d91993ca1686b6ebd70b8711`, its numeric budgets, W0–W6 and validation commands, and explicitly authorized Story 6.4. The detached approval records the exact session statement. OR16's specification obligation is resolved; runtime NFR8 acceptance and assurance/readiness gates remain separate.

**Acceptance Criteria:**

**Given** current live delivery, retry, reconciliation, and rebuild paths are inventoried
**When** the projection cost-and-sequence specification is written
**Then** it identifies every stream-head read, event-range read, checkpoint/delivery-state read and write, dispatch mode, handler contract, retry/fallback path, lifecycle transition, persistence boundary, metric, and test seam
**And** it distinguishes live incremental delivery, replay/reconciliation, full-replay rebuild, incremental rebuild, and legacy compatibility behavior without treating one page as a complete stream.

**Given** projection work is already at the authoritative stream head
**When** checkpoint short-circuit behavior is specified
**Then** the artifact defines the minimal metadata and persisted evidence required to prove `checkpoint == head`, the permitted zero-event outcome, and the exact read/write/handler-call budget for that path
**And** no handler, full-stream read, checkpoint advance, lifecycle completion, or `Current` claim occurs from an unvalidated, stale, unscoped, unreadable, or unavailable checkpoint.

**Given** a valid projection checkpoint lags the frozen or observed stream head by `delta`
**When** tail delivery is specified
**Then** reads begin at `checkpoint + 1`, remain ordered, contiguous, duplicate-free, page-bounded, and capped at the admitted head, with a measurable cost model expressed in metadata reads, range reads, events delivered, and durable mutations as a function of `delta` and configured page size
**And** gap, reversal, duplicate conflict, changing head, unreadable event, cancellation, or limit exhaustion has a typed fail-closed or retry/reconciliation outcome without advancing beyond proven contiguous completion.

**Given** handlers support different application semantics
**When** optimized dispatch and fallback are designed
**Then** every route declares whether it can consume a prior durable projection state plus a contiguous tail or requires canonical full replay, and the capability/version negotiation and compatibility rules are explicit
**And** an unsupported, ambiguous, legacy, or failed incremental route uses the approved safe full-replay/rebuild path rather than receiving a tail as if it were a complete stream or silently fabricating state.

**Given** duplicate, concurrent, stale, same-sequence-conflicting, or future-gap updates may arrive through multiple replicas
**When** the source-sequence guard is specified before any cost reduction
**Then** its authoritative identity is tenant, domain, aggregate, and projection type; exact duplicate identity derives from the persisted EventStore `MessageId`; and positive contiguous aggregate sequence is never treated as global ordering
**And** compare-and-set/transaction, fencing, retry, same-sequence content conflict, stale no-op, gap deferral, and newer contiguous acceptance outcomes are defined so an older attempt cannot overwrite or finalize newer projection state.

**Given** projection state, detail/index batches, completion receipts, checkpoint, freshness, and lifecycle evidence can span durable components
**When** commit and crash-recovery behavior is specified
**Then** the artifact identifies the single proof boundary that permits contiguous checkpoint advancement and `Current` status, plus readback, ambiguity reconciliation, rollback/compensation, and resume behavior for every partial-failure point
**And** cost optimization cannot expose staged state, advance a checkpoint before durable handler completion, erase bounded duplicate proof, replace the last complete live model, or turn attempted work into success evidence.

**Given** Stories 1.18 and 1.19 own production correctness
**When** checkpoint short-circuit, tail delivery, sequence guards, paging, or fallback mechanics are proposed
**Then** a preservation matrix traces every duplicate, gap, fencing, proof-horizon, page-safety, staging, promotion, lifecycle, replay-equivalence, cancellation, and protected-event invariant to the proposed design and regression evidence
**And** any design that weakens those guarantees, relies only on aggregate-wide checkpoints, sorts malformed input into validity, publishes partial-page state, or bypasses the production handler/store path is rejected.

**Given** operators and Admin surfaces need truthful cost and freshness evidence
**When** telemetry and UX-facing contracts are specified
**Then** bounded-cardinality metrics and typed reason codes cover head/checkpoint/lag, events and pages read, selected delivery mode, short-circuit, fallback, guard rejection, reconciliation, and terminal outcome with tenant-safe correlation
**And** lifecycle/provenance remains `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, `Local-only`, or `Unknown` as warranted until authoritative persisted completion proves `Current`, without logging or returning raw payloads or secrets.

**Given** format, handler, checkpoint, or writer-protocol changes may affect deployed versions
**When** compatibility is analyzed
**Then** additive versus breaking changes, schema/version negotiation, migration/cutover, mixed-writer and rolling-upgrade behavior, rollback/downgrade limits, provider portability, rejected alternatives, and open decisions are explicit
**And** no unresolved sequence authority, commit boundary, fallback, quantitative cost, correctness-preservation, or migration decision may be deferred into Story 6.4.

**Given** Story 6.3 completion is requested
**When** `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` is reviewed
**Then** it records the exact accepted scope, design/version or content digest, quantitative cost budgets, invariants and preservation matrix, compatibility posture, validation matrix, rejected alternatives, open decisions, named approver, approval date, and explicit authorization for Story 6.4
**And** missing, stale, self-declared, conditional, or scope-mismatched approval keeps Story 6.3 backlog and Story 6.4 unauthorized.

### Story 6.4: Projection Cost And Sequence Guard Implementation

As an operator of long-lived streams,
I want current projections to short-circuit and lagging projections to process only a safe contiguous tail,
So that projection work remains bounded while duplicate, stale, and out-of-order delivery cannot regress durable state.

**Requirements coverage:** Primary ownership of FR33's projection-cost and sequence-guard runtime slice and NFR8's avoidable-replay bounded-cost outcome; supporting NFR6 duplicate/order safety, NFR7 durable mutation safety, NFR12 compatibility, and NFR16 production-path evidence.

**Architecture constraints:** AD-7, AD-8, AD-12, AD-13, and AD-20. Implementation conforms exactly to the approved Story 6.3 artifact and preserves every production correctness invariant and proof boundary established by Stories 1.18 and 1.19.

**UX coverage:** Projections surfaces may show support-safe head/checkpoint/lag, delivery mode, lifecycle, fallback, guard-rejection, and cost evidence. They enable only approved actions for the authoritative state and never show `Current` merely because an optimized attempt started or returned locally; raw events, projection state, secrets, provider detail, and stack traces remain excluded.

**Dependencies:** Story 6.3 must be complete with a valid approval explicitly authorizing this implementation, and Stories 1.18 and 1.19 must remain complete with their production-path regression evidence. The version-2 delivery-state protocol, EventStore message identity, scoped checkpoints, lifecycle fencing, and staged rebuild/promotion mechanisms remain authoritative.

**October 15 authorization.** Story 6.4 entered the backlog with authorization to implement the owner-approved version 1 specification at `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md`, normative SHA-256 `78e453a7af3daca5191731c2a6aff5e631db73d6d91993ca1686b6ebd70b8711`. Preflight must verify that digest, detached named approval and the preserved Stories 1.18/1.19 evidence before runtime edits. At authorization, legacy delivery called `GetEventsAsync(0)`. On November 20 the tracker records Story 6.4 in progress. NFR8 runtime acceptance requires current-candidate evidence for the approved W0–W6 workload.

**Acceptance Criteria:**

**Given** Story 6.4 implementation preflight runs
**When** the Story 6.3 artifact and its prerequisites are inspected
**Then** `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` exists, its accepted version/content identity and named approval are valid, all required decisions are closed, Stories 1.18 and 1.19 remain satisfied, and the artifact explicitly authorizes Story 6.4
**And** implementation and tests trace to exact approved sections; absent, stale, conditional, or scope-mismatched approval stops work instead of selecting an optimization or guard locally.

**Given** a projection-scoped durable checkpoint equals the authoritatively read stream head
**When** live projection delivery runs
**Then** it completes the approved metadata-only short-circuit with zero event-envelope reads, zero handler/batch calls, zero projection-state writes, and zero checkpoint advancement
**And** the outcome is recorded with the approved support-safe evidence without inventing a lifecycle transition, freshness version, activation completion, or `Current` status unsupported by persisted production-path state.

**Given** a valid checkpoint is behind the admitted stream head by `delta`
**When** an incremental-capable projection is delivered
**Then** only the ordered contiguous range from `checkpoint + 1` through the admitted head is read in approved bounded pages and supplied with the prior durable state/context required by the approved handler contract
**And** measured metadata reads, range reads, event count, page count, handler calls, and durable mutations satisfy every quantitative Story 6.3 budget as a function of `delta` and configured page size rather than total stream length.

**Given** a route is full-replay-only, legacy, capability-ambiguous, incrementally unsupported, or rejects safe incremental handling
**When** live delivery selects its mode
**Then** it follows the exact approved canonical full-replay/rebuild fallback with bounded paging and explicit reason evidence
**And** no tail or page is presented as a whole stream, no partial-page result replaces the complete live model, and fallback does not bypass the duplicate/gap guard, lifecycle fence, staging, readback, or promotion contract.

**Given** an exact duplicate, active duplicate, stale lower sequence, same-sequence identity/content conflict, reversed input, future gap, or newer contiguous event reaches any optimized production route
**When** admission and the source-sequence guard execute
**Then** exact persisted `MessageId` duplicates are coalesced or no-op, stale work cannot mutate state, conflicts fail closed, gaps remain retryable/reconcilable, malformed order is rejected without sorting, and only proven contiguous newer work can proceed
**And** guard identity remains tenant/domain/aggregate/projection-scoped, aggregate sequence is never treated as global order, and legacy aggregate-wide checkpoints cannot authorize projection-scoped mutation.

**Given** two or more replicas race to process overlapping or differently ordered tails
**When** they reserve, apply, persist, checkpoint, retry, expire, or resume work
**Then** the approved conditional-write, transaction, reservation, and fencing protocol permits one logical contiguous outcome and prevents an older token or stale state from overwriting or finalizing newer work
**And** every loser converges to duplicate, retry, reconciliation, or typed conflict without repeated logical detail/index writes, lost completion proof, checkpoint regression, or duplicate notification.

**Given** projection state, coordinated read-model batches, completion receipts, checkpoint, freshness, and lifecycle evidence are updated
**When** success, cancellation, handler/storage failure, lost response, crash, or readback ambiguity occurs at each durable boundary
**Then** checkpoint and `Current` evidence advance only after proven durable handler completion and required persisted readback, using the same stable dispatch/batch identity on safe retry
**And** incomplete work remains fenced, stale, rebuilding, degraded, unavailable, or reconcilable as approved while the last complete live model remains visible and staged/ambiguous state is never promoted silently.

**Given** checkpoints or delivery evidence are absent, corrupt, provider-opaque, unreadable, ahead of the stream, outside the retained proof horizon, or from an unsupported protocol version
**When** optimized delivery evaluates them
**Then** each case follows its approved typed fail-closed, migration, fallback, or authenticated reconciliation path and emits bounded diagnostic evidence
**And** it never assumes sequence zero or freshness, destroys audit-relevant evidence, performs an unbounded replay accidentally, or reports a successful optimization from unknown provenance.

**Given** Admin and telemetry consumers inspect optimized projection delivery
**When** short-circuit, tail, fallback, duplicate, gap, conflict, reconciliation, failure, and success paths run
**Then** the approved bounded-cardinality metrics and typed reason codes report head/checkpoint/lag, pages/events read, selected mode, guard outcome, durable terminal state, and tenant-safe correlation
**And** displayed lifecycle/provenance and enabled actions agree with authoritative persisted evidence without exposing raw event/read-model content, secrets, cross-tenant identifiers, provider internals, or stack traces.

**Given** rolling upgrade, mixed writer/handler versions, migration, rollback, and downgrade scenarios execute
**When** optimized and legacy components interact
**Then** supported combinations negotiate and preserve state correctly while unsupported combinations fail or fall back exactly as approved without corrupting projection state, checkpoint, lifecycle, or completion history
**And** public/package compatibility, existing generic gateway behavior, and provider-portable semantics remain within the Story 6.3 boundary.

**Given** Story 6.4 completion is requested
**When** current-head, long-stream small-tail, multi-page tail, full-replay fallback, exact duplicate, stale, gap, conflict, multi-replica race, cancellation/crash/resume, corrupt evidence, protected-event, lifecycle, compatibility, and rollback scenarios run through production orchestration, handlers, persisted stores, and Redis/DAPR sidecars
**Then** persisted detail, index, batch receipt, delivery state, lifecycle, freshness, retry/reconciliation work, and checkpoints equal the canonical single in-order baseline, and exact read/call/byte evidence satisfies the approved cost budgets
**And** the complete Stories 1.18/1.19 regression corpus, focused tests, Release build, and live-sidecar lanes pass with no unexpected skips, warnings, errors, or leaked processes; event upcasting and cancellation-interface work remain outside this story.

### Story 6.5: Event Versioning And Upcasting Spec

As a platform architect,
I want the focused event-evolution design work reconciled in one approved AD-13 artifact,
So that Story 6.6 can implement one consistent, content-bound contract.

**Requirements coverage:** Primary ownership of FR33-C5's final event-versioning/upcasting, event-identity, and published cancellation-seam specification gate; supporting NFR7, NFR12, NFR18, and NFR19 planning. This enabler does not deliver runtime capability.

**Architecture constraints:** AD-5, AD-6, AD-7, AD-12, and AD-13. Persisted history remains immutable replay authority. The single normative artifact must close metadata, registry, writer, reader, publication, migration, failure, cancellation, and compatibility decisions with quantitative bounds and vectors before Story 6.6 starts.

**UX coverage:** No direct UI implementation. The approved artifact defines support-safe Type Catalog, stream, replay, and failure evidence without exposing payloads, secrets, provider detail, stack traces, or assembly-qualified CLR names as public identity.

**Dependencies:** Stories 6.5a, 6.5b, 6.5c, and 6.5d provide reviewed section candidates and dispositions. Story 6.5 integration splices and cites them and adds no new record, codec, state, or exit; a gap that would need one returns to the owner (decision D-SPLIT, 2026-09-30). Current contracts, storage/replay/projection/subscription paths, and package compatibility remain inputs. Epic 8's optional protection engine is not a prerequisite.

**Classification:** Architecture/readiness gate. The owner’s approval in this conversation accepts the design. Story 6.6 starts when the owner requests implementation; specification completion does not count as runtime implementation progress.

**Current reconciliation:** The reviewed outputs of Stories 6.5a–6.5d are integrated into `_bmad-output/implementation-artifacts/spec-event-versioning-upcasting.md`. Jérôme Piquot approved the design in this conversation and requested pragmatic validation for one contributor. Story 6.5 is complete. Three original reviews and their 16 corrected findings remain recorded; the focused reused-investigator amendment review is complete with both findings corrected, and all six relevant local checks passed. Approval accepts the specification; all 20 runtime/provider verification obligations and 47 implementation/evidence follow-ups remain open. Story 6.6 starts when the owner requests it.

**Acceptance Criteria:**

**Given** Stories 6.5a–6.5d have reviewed outputs
**When** their contracts are integrated into the single normative artifact
**Then** every writer, reader, publication, migration, identity, cancellation, and compatibility seam has one consistent schema, algorithm, numeric bound, failure outcome, and validation vector
**And** every `BH37-1` through `BH37-10` finding has an explicit accepted or rejected disposition with no unresolved decision deferred into Story 6.6.

**Given** Story 6.5 completion is requested
**When** the integrated artifact and relevant local checks are reviewed
**Then** its metadata and registry rules, matrices, compatibility/migration plan, vectors and actual reviewed input pins validate, and the owner’s conversational approval is recorded with a tooling-computed content digest
**And** normal owner commits, unrelated working-tree changes and submodule advancement do not block completion; material technical changes still receive owner review.

### Story 6.5a: Event Contract, Writer, and Migration Evidence Spec

As a platform maintainer, I want the event contract, bounded writer, actor evidence, and retained-history migration rules specified so that new and legacy events have deterministic admissible provenance.

**Requirements coverage:** Supporting FR33-C5 event identity/version and compatibility design; Story 6.5 retains final approval ownership. **Classification:** Specification work; no runtime capability or independent 6.6 authorization.

**Dependencies:** Current event/wire/actor/result contracts and `_bmad-output/implementation-artifacts/spec-event-versioning-upcasting.md` as an unapproved candidate. **Deliverable:** Reviewed section candidate and `BH37-1`, `BH37-2`, `BH37-6`, `BH37-7`, `BH37-8` dispositions in `spec-6-5a-event-contract-writer-and-migration-evidence.md`.

**Acceptance Criteria:** The proposed exact metadata/registry, bounded writer admission, V1/V2 and retained-history branches, actor readback, no-op, command outcome, migration, compatibility, and cancellation rules have concrete schemas, limits, typed outcomes, and verification vectors; no runtime edits or self-approval occur.

### Story 6.5b: Verified Read, Replay, and Projection Spec

As a platform maintainer, I want one authenticated bounded read and upcast design so that replay, projection, query, backup, and inspection cannot diverge or publish partial state.

**Requirements coverage:** Supporting FR33-C5 shared evolution/read and cancellation design; Story 6.5 retains final approval ownership. **Classification:** Specification work; no runtime capability or independent 6.6 authorization.

**Dependencies:** Story 6.5a's identity/source contracts and the current reader/replay/projection/query inventory. **Deliverable:** Reviewed section candidate and `BH37-3`, `BH37-4`, `BH37-5`, `BH37-10` dispositions in `spec-6-5b-verified-read-replay-and-projection.md`.

**Acceptance Criteria:** The proposed source proof, chain/payload validation, complete-prefix paging, timeline, scratch/byte budgets, successor ownership, checkpoint, last-good-state, cancellation, and cross-consumer vectors are deterministic and compatible; no runtime edits or self-approval occur.

### Story 6.5c: Publication, Subscription, and Rollout Spec

As a platform maintainer, I want publication, route effects, poison handling, and mixed-fleet rollout fixed so that redelivery and migration preserve one verifiable event identity.

**Requirements coverage:** Supporting FR33-C5 delivery/rollout design and NFR7 no-silent-loss planning; Story 6.5 retains final approval ownership. **Classification:** Specification work; no runtime capability or independent 6.6 authorization.

**Dependencies:** Stories 6.5a/6.5b's source and effective-view rules, current outbox/subscription/transport paths, and the unapproved normative candidate. **Deliverable:** Reviewed section candidate and `BH37-9` disposition in `spec-6-5c-publication-subscription-and-rollout.md`.

**Acceptance Criteria:** The proposed pinned publication and delivery bytes, membership/route/effect receipts, complete-route acknowledgement, legacy handoff, poison capture, provider probes, key retention, time-offset digest, compatibility, and rollout vectors are deterministic; no runtime edits or self-approval occur.

### Story 6.5d: Hold Lifecycle, Resume, and Legacy Admission Spec

As a platform maintainer, I want every hold, wait, and legacy-admission mechanism that event evolution introduces to have a designed exit, bounded storage, activation slice, and checked codec so that no command, delivery, or pin is stranded and Story 6.5 integration invents nothing.

**Requirements coverage:** Supporting FR33-C5 delivery/recovery design and NFR7 no-silent-loss and NFR12 compatibility planning; Story 6.5 retains final approval ownership. **Classification:** Specification work; no runtime capability or independent 6.6 authorization.

**Dependencies:** Stories 6.5a–6.5c's reviewed candidates; the loop-1 integration rules `[I-06]`, `[I-10]`, `[I-12]`, `[I-14]`–`[I-17]`, `[I-29]`–`[I-31]`, `[I-36]`, `[I-37]`, `[I-45]`, and `[I-46]` in the unapproved AD-13 candidate at `288a6190`, as draft input only; owner decision D-RESUME. **Deliverable:** Reviewed section candidate, integration handoff, and dispositions for review-pass-1 groups G-A…G-J (6.5d-owned parts) and the 54 review-pass-2 findings routed here, in `spec-6-5d-hold-lifecycle-resume-and-legacy-admission.md`.

**Acceptance Criteria:** Every hold or wait state has a stated exit; every stored record has a charge or ceiling and a tenant offboarding/erasure rule; every rule names its activation slice; every new record or codec has tags and an independently recomputed known answer checked by an embedded verifier; every reason-code or outcome set is closed for every raiser. The D-RESUME operation re-arms the same committed events under the same MessageId without re-executing the command, and amends the imported 6.5c closure fence in place. Refinements are deferred only where Story 6.5 can close them by citation or as a Story 6.6 verification obligation. No runtime edits or self-approval occur.

### Story 6.6: Event Versioning And Upcasting Implementation

As a domain author,
I want to declare an event payload version, register upcasters that convert older stored payloads when they are read, have malformed event identity rejected, and receive the caller's cancellation token in my handlers,
So that I can evolve event schemas without rewriting history.

**Requirements coverage:** Primary ownership of FR33-C6 (upcasting, metadata identity rejection, published cancellation seams). Supporting NFR7 (fail closed, never skip silently), NFR12 (additive; version-1 events unchanged), NFR16 (one persisted production-path test) and NFR18 (upcaster discovery is a reflection convention inventoried by Story 6.7).

**Architecture constraints:** AD-1, AD-6, AD-13 (2026-10-09 pragmatic scope) and AD-32. Stored events are never rewritten; upcasting changes only the in-memory payload a domain service deserializes. Event state stays actor-owned through Dapr; the story adds no application SQL, and no test reads the state store directly.

**UX coverage:** None required. Admin stream and event views keep showing stored data and may show the stored payload version where their DTOs already carry it.

**Dependencies:** None blocking.

**Current reconciliation (2026-10-09):** Rescoped by owner decision in sprint-change-proposal-2026-10-09: this story's design, tasks and acceptance criteria are the governing specification; the Story 6.5 specification and the Story 6.6 amendments of 2026-10-05, 2026-10-06 and 2026-10-08 are historical context only. The first attempt (2026-10-04 to 2026-10-09) built dormant scaffolding that Task 1 retires. Review action items P1–P17 of the first attempt are superseded by AC1 and AC2. The same day, a review of this text (owner-approved) added the guard relaxation, version carriers, failure dispositions, deployment order and identity read rules below.

**Design — versioning and upcasting (owner-approved 2026-10-09; names of new types and members are indicative):**

- **Declared version.** A domain event type declares its current payload version with `[EventPayloadVersion(n)]`, where 1 ≤ n ≤ 1024. Without the attribute, or with n = 1, the version is 1.
- **Write.** Version-1 events are persisted exactly as today, with no `PayloadVersion`; a stored `PayloadVersion` of 1 reads as absent. An event of version n ≥ 2 stores `PayloadVersion = n`, keeps `MetadataVersion` 1, and keeps the CLR type name as `EventTypeName`. `EventContractType` and metadata V2 stay unused, and the existing metadata-V2 write fence (`EventPersister` refuses `MetadataVersion` 2) stays. Both domain-result producers (`DomainServiceWireResult.FromDomainResult` and the bounded V1 producer and response) set `PayloadVersion` from the declared version; a pre-serialized `ISerializedEventPayload` whose `PayloadVersion` (null = 1) differs from its type's declared version is rejected.
- **Version carriers.** Every event DTO carries the stored version in exactly one field (null = 1), and every builder copies it: `PayloadVersion` on `EventMetadata`, `DomainServiceWireEvent` and `EventStoreDomainEventEnvelope`; the existing `StoredPayloadVersion` on `ProjectionEventDto` and `ReplayEventEnvelope`; a new nullable `PayloadVersion` on `StreamReadEvent`. The other first-attempt version fields (`EffectivePayloadVersion`, and `StoredPayloadVersion` on the subscription envelope) stay unused and are refused when non-null.
- **Upcaster.** An upcaster implements `IEventPayloadUpcaster` (not the obsolete `IEventUpcaster` shell), which exposes the `EventTypeName` and `FromVersion` it accepts, an optional `TargetEventTypeName` for renames (null keeps the name), and `JsonObject Upcast(JsonObject payload)`, which produces version `FromVersion + 1`. Each upcaster is one step of the upcaster chain. A rename step outputs the target type at `FromVersion + 1`, so the target type declares at least that version; if the target type has older history of its own, that history needs its own steps. Upcasters are pure: the same input always gives the same output (no clock, random IDs, I/O or scoped services).
- **Discovery.** Upcasters, public or not, are discovered from the assemblies already scanned for aggregates and projections and from the event-contract assemblies of subscriber hosts, and can also be registered explicitly with `AddEventPayloadUpcaster<T>()`; a type found both ways counts once. Each host that reads events builds one immutable registry at startup and validates it (AC4).
- **Read.** One shared client component runs the upcaster chain before CLR type resolution and deserialization. Every domain-service read path calls it: command-time state rehydration (including events embedded in a snapshot's state), replay/reconstruction (including the static `AggregateReplayer`), projections (the SDK upcasts each event of a `/project` or `/project/v2` request before the handler sees it) and subscriptions. A path that cannot reach the registry behaves as if no step is registered. Step lookup matches the stored `EventTypeName` with the same full-name, short-name and alias rules as Apply/handler resolution. When no step applies, the payload bytes go to deserialization untouched; otherwise the payload is parsed once with the existing bounded replay JSON limits and case-insensitive property names.
- **Known types.** An event type is known to a service when its stored or renamed name resolves through that service's Apply, handler or subscription registrations. Upcasting and the AC5 failures apply to known types only; unknown names keep today's behaviour. A domain service that maps its own `/project` endpoint instead of the SDK's is not supported for versioned events.
- **Server.** The EventStore server does not upcast; it stores, publishes and forwards `PayloadVersion` unchanged.
- **Deployment order.** (1) Every EventStore server replica runs the 6.6 release: an older server either drops `PayloadVersion`, storing version-n bytes as version 1 for good, or refuses the write. (2) Every consumer of the event type (all replicas of the domain service and of its projection and subscriber hosts) runs a 6.6 SDK release. (3) Only then does a release declare the new version together with its upcaster. During step 3's rolling deployment, replicas still on the step-2 release refuse the versioned events (AC5) and retry instead of misreading them.

**Tasks:**

1. Retire the dormant first-attempt scaffolding (time-box: 1 day).
   - Keep the live pieces: `IAsyncDomainProcessor`, `IAsyncAggregateReplay`, bounded V1 wire parsing, `EventLogicalDigest`, legacy command replay admission, and the nullable `PayloadVersion`/`EventContractType` metadata fields. If removing a listed group would change live behaviour, leave that group in place, note it in the archive README, and do not refactor it.
   - Delete internal code that has no production caller, together with its tests: logical source/reconstruction/replay operations except `EventLogicalDigest`; checkpoint, anchored replay/continuation, snapshot issue/replace/rewitness; logical command state; logical query model; managed artifact/loader observation; proof framing/runtime-options codecs; the inert registry, upcast executor and evolution service, with their client scratch/writer implementations.
   - Delete the 30 scripts matching `scripts/verify-dapr-logical-*`, `scripts/verify-event-evolution*` and `scripts/prepare-event-evolution-candidates*`, with their fixtures; `.github/workflows/event-evolution-local-guards.yml`; the `ci.yml` `event-evolution-compatibility` job; and the `ci.yml` `contracts` job step "Verify current Dapr-only event evolution boundary", which runs `scripts/verify-event-evolution.py`.
   - Keep the shipped public types (`IEventUpcaster`, `EventUpcastResult`, `IV1Downserializer`, `V1DownserializeResult`, `AddEventStoreEventEvolutionManifestCandidate`, `AuthenticatedRawEvent`, `AuthenticatedRawEventPage`, `IAuthenticatedRawEventSource` in Contracts and in Server, `IBoundedPayloadWriter`, `IBoundedScratchAllocator`, `IReadOnlyPayload`, `ScratchSpanAction`) as `[Obsolete]` shells without behaviour, to be removed at the next major release. Mark a type obsolete only after its internal references are gone: under warnings-as-errors, any remaining reference fails the build (CS0618).
   - Move the first-attempt 6.6 planning documents to `_bmad-output/implementation-artifacts/archive/story-6-6-first-attempt/` and delete `_bmad-output/implementation-artifacts/evidence/story-6-6/` from HEAD, together with the tests that read those files (for example `EventEvolutionObligationAuditTests`). Record the last commit containing them in the archive README.
2. Implement versioning and upcasting (AC1–AC5).
   - Relax every current refusal of `PayloadVersion` for metadata V1 with no `EventContractType` and a version of 1–1024. Today the refusals are in `EventPersister` (V1 branch), `LegacyEventReadGuard`, `EventPublisher`, `DaprDomainServiceInvoker`, `DaprAggregateStateReconstructor`, `DomainServiceRequestRouter`, `BoundedV1WireResultAdmission`, `BoundedV1DomainResultProducer`, `DomainProjectionEvolutionAdmission`, `AggregateReplayer`, `DomainProcessorStateRehydrator`, `LegacyCommandReplayJsonAdmission`, `EventStoreDomainEventProcessor` and `RetainedIdentityHistorySourceReader`; confirm the inventory with `git grep -n PayloadVersion src`.
   - Keep refusing metadata V2, a non-null `EventContractType` and the first-attempt `Effective*`/proof fields on every path. Update the tests that pin the old refusal messages.
3. Implement the identity validator (AC6).
   - Preflight, before enabling the read-side check: review the Git history of every event-writing path against each AC6 rule (the event state store is not inspected directly, AD-1). The legacy GUID `MessageId` is already handled by AC6. If any other rule would reject legitimately stored events, stop and ask the owner instead of weakening the rule silently.
4. Close the cancellation-seam gaps (AC7).
5. Add evidence and documentation (AC8).

**Acceptance Criteria:**

**AC1 — Write.**
**Given** an event of a type without a version attribute, or with `[EventPayloadVersion(1)]`
**When** it is persisted
**Then** its stored envelope is identical to the envelope written before Story 6.6, with no `PayloadVersion`.

**Given** an event of a type declaring `[EventPayloadVersion(3)]`
**When** it is persisted
**Then** `PayloadVersion` 3 travels unchanged through the wire result, persisted envelope, published envelope, stream read, projection and subscription payloads, and the domain service, and is never dropped or relabelled.

**AC2 — Upcast on read.**
**Given** stored history mixing older and current payload versions of the same event type, with a step registered for every version
**When** a domain service rehydrates state for a command (including events embedded in a snapshot), replays or reconstructs, projects (including `/project` and `/project/v2` dispatch) or handles a subscription
**Then** each older payload passes exactly once through each step from its stored version up to the current version, in ascending order, before deserialization
**And** the resulting state equals the state produced by the same history written at the current version, while stored bytes, `MessageId`, sequence and `CorrelationId` stay unchanged.

**AC3 — Rename.**
**Given** a step whose `TargetEventTypeName` is set
**When** it runs
**Then** the event deserializes as the renamed CLR type through the existing Apply/handler resolution, and projection handlers receive it under the target name.

**AC4 — Startup validation.**
**Given** any of the following:
- two upcasters for the same `(EventTypeName, FromVersion)` (the same upcaster type found by discovery and by explicit registration counts once);
- a `FromVersion` below 1, or a step whose output version is above 1024;
- an `[EventPayloadVersion]` value outside 1–1024;
- an event type declaring version n ≥ 2 without a continuous chain of steps from version 1 (possibly under an older name) up to n;
- a step whose output version neither feeds another step nor equals the declared current version of its output event type;
- a `TargetEventTypeName` that does not resolve to a known event type;
- an event type declaring version n ≥ 2 that is not serialized as JSON

**When** the host starts
**Then** startup fails with a message naming the event type and version.

**AC5 — Fail closed.**
**Given** any of the following for a known event type:
- the registered steps do not reach the type's declared current version;
- a stored version above the type's declared version, or a stored `PayloadVersion` outside 1–1024;
- after the chain, a version that differs from the declared version of the resolved CLR type;
- an upcaster that throws or returns null, or an upcast payload that does not deserialize

**When** any read path meets it
**Then** the read fails with a typed error naming the event type and version; nothing is skipped, no state or checkpoint advances, and no handler effect occurs
**And** the error carries the event type, stored version, sequence and upcaster type, plus only the type name of any inner exception; payload content and upcaster exception messages are neither logged nor chained
**And** a subscription returns the retryable result (HTTP 503, as `RetryableCapabilityMismatch` does), never marks the event completed and never uses the acknowledge-and-drop `FailedInvalidPayload` path; a projection fails without advancing its checkpoint.

**AC6 — Identity validation.**
**Given** an event about to be persisted
**When** any identity component is absent or malformed
**Then** the append is rejected before any state is staged, with a typed error naming the component. The components and rules are:
- tenant, domain and aggregate ID: the `AggregateIdentity` grammar;
- aggregate type and event type name: non-blank;
- `MessageId`: a valid ULID;
- `CorrelationId`: the AD-32 rule, 1–128 ASCII alphanumeric or hyphen characters;
- `CausationId`: non-blank, with the same characters and length limit as `CorrelationId`;
- sequence: ≥ 1.

**And** the same single `Contracts` validator runs at every stored-event read chokepoint (the current `LegacyEventReadGuard.RequireUnversioned` call sites: `EventStreamReader`, the `AggregateActor` range reads and `ProjectionEventWireBuilder`) and in the subscription envelope check, so a stored event that does not pass fails closed instead of being applied
**And** on read, `MessageId` also accepts the 36-character GUID form that `EventPersister` wrote until 2026-03-15 (`671e4523`)
**And** the subscription check validates `Domain`, `CausationId` and `AggregateType` only when present, and a failure there uses the AC5 retryable disposition.

**AC7 — Cancellation seams.**
**Given** a request carrying the caller's cancellation token
**When** it reaches a legacy `IDomainProjectionHandler`, a processor registered through `AddEventStoreClient<TProcessor>`, or an aggregate `Handle` method
**Then** the handler, processor or method receives that same token instance through these seams:
- `IDomainProjectionHandler` gains a token-aware default interface method. The `/project` endpoint, `LegacyDomainProjectionHandlerAdapter`, and a new token overload of `DomainProjectionDispatcher.Project` call it with the request token.
- `AddEventStoreClient<TProcessor>` also registers the keyed `IAsyncDomainProcessor` when the processor implements it. The key is the domain name that `AssemblyScanner` derives (`NamingConventionEngine.GetDomainName`), so `DomainServiceRequestRouter` delivers `/process` requests to it.
- The `Handle` convention accepts an optional trailing `CancellationToken`, after the state or after the `CommandEnvelope`. When an aggregate has both a token-aware and a token-less `Handle` for the same command, the token-aware one is used.

**And** existing `IDomainProcessor`, `IAggregateReplay` and projection-handler implementations compile and behave unchanged, and no touched path replaces an available caller token with `CancellationToken.None`
**And** tests assert the token instance or cancel during execution; a token cancelled before dispatch does not count, because it throws before any handler runs.

**AC8 — Evidence and completion.**
**Given** completion is requested
**When** checks run
**Then** all of the following hold:
- Unit tests cover the upcaster chain: single step, multiple steps, rename, a payload needing no step (bytes untouched), missing step, too-new and out-of-range stored versions, a stored name variant that skips the chain, a throwing or null-returning upcaster, an event embedded in a snapshot, and every startup-validation case.
- Unit tests show a version-2 event passing every refusal site relaxed in Task 2.
- Unit tests cover the identity validator, one case per component, on append and on read, including the legacy GUID `MessageId` on read.
- Tests cover the three cancellation seams.
- One end-to-end test in `tests/Hexalith.EventStore.Server.Tests` (run by the existing CI) goes through the real write and read path (`AggregateActor`, `EventPersister`, `EventStreamReader` and domain-service routing), with actor state round-tripped through System.Text.Json. It seeds version-1 history as serialized payloads under the event's name, declares the event type at version 2 with an upcaster, persists a version-2 event, and rehydrates. It asserts the persisted envelopes (version-1 envelopes without `PayloadVersion`, the version-2 envelope with `PayloadVersion` 2, stored version-1 payload bytes unchanged), the published envelope, and the resulting aggregate state.
- `docs/concepts/event-versioning.md` explains how to version an event, write a pure upcaster, rename an event, and follow the deployment order in the Design. It also says that subscriptions retry events they cannot upcast, so operators configure Dapr resiliency `maxRetries` and a dead-letter topic.
- Task 1's retirement is complete, or each group left in place is noted in the archive README.
- The Release build with warnings-as-errors and every affected test project pass in the existing CI.

**Out of scope:**
- kebab-case contract identity and metadata V2
- application digest, provider attestation or logical-readback proofs
- checkpoint, anchored, snapshot-rewitness and command-state models
- bounded scratch/writer memory accounting and artifact-hash loader admission
- mutation-kill scripts, sealed evidence packets, content-digest approvals, new CI workflows and live-sidecar qualification lanes
- rolling-upgrade and downgrade matrices (replaced by the documented deployment order)
- V1 downserialization, publication pins and receipts, hold/resume lifecycle
- Admin UI or Type Catalog work, and offline rewrite of stored events
- consolidating the gateway's correlation-ID predicate with the AD-32 rule (DW-543)

Findings outside these acceptance criteria go to `deferred-work.md` as optional follow-ups, not to this story.

### Story 6.7: AOT And Trimming Posture Reference

As a platform maintainer,
I want the AOT and trimming posture documented and tied to the build,
So that no package claims AOT or trimming compatibility while reflection conventions remain load-bearing.

**Requirements coverage:** Primary NFR18, OR6, and gate G-NFR18. Supporting: Stories 6.5 and 6.6.

**Architecture constraints:** None new.

**Dependencies:** The owner’s scoped authorization recorded in the owning spec under AD-12 for gate G-NFR18.

**Acceptance Criteria:**

**Given** `docs/reference/aot-and-trimming-posture.md`
**When** it is reviewed
**Then** it states that AOT and trimming are not targets while reflection conventions remain load-bearing, and inventories those conventions
**And** its content digest and review are recorded.

**Given** the release package set
**When** the build guard bound by this story runs
**Then** it fails if any release package declares `IsAotCompatible` or `IsTrimmable` as true while the posture says AOT and trimming are not targets
**And** a seeded violation proves the guard fails.

**Current reconciliation (2026-11-29):** Done and attested. Story 6.7 delivered `docs/reference/aot-and-trimming-posture.md` and `AotTrimmingPostureTests` (8/8 passing; `ReleasePackageManifestTests` 127/127 passing). On `2026-11-29`, the owner (`Administrator` / `jpiquot`) recorded `single-maintainer-attested` review of the current page bytes at SHA-256 `99395b0adf8f86c8c18bf58f57e863c52f91bf03d068eca7f000965972126a61` ([sprint-change-proposal-2026-11-29-readiness-decisions.md](sprint-change-proposal-2026-11-29-readiness-decisions.md)), closing PRD §12 `OR6`, `G-NFR18`, and Epic 6 retrospective items 5 and 6.

<!-- Epic 6 story set confirmed complete for planning. -->

## Epic 7: Operators Can Diagnose, Recover, and Administer Honestly

Operators can inspect delivery and projection evidence, recover poison events, use an accessible consolidated Admin UI, retrieve production secrets safely, and distinguish implemented, unavailable, accepted, and confirmed operations.

**Independent delivery tracks:**

- **7A Delivery semantics:** Story 7.1.
- **7B Admin trust and UX:** Stories 7.2–7.5, 7.14, 7.19, 7.20 and 7.23.
- **7C Production operations:** Stories 7.6–7.9.
- **7D Test evidence:** Stories 7.10–7.13.
- **7E Planning backlog:** Stories 7.15–7.18.

Each track is independently schedulable and closable. No cross-track dependency exists unless a story states it explicitly; Epic 7 completes only when every required track reaches its own closure condition. Stories 7.14, 7.19, and 7.20 evolve `src/Hexalith.EventStore.Admin.UI` in place as one ordered UX sequence. Stories 7.15–7.18 are completed planning artifacts only and authorize no runtime implementation.

### Story 7.1: Delivery Contract And Poison Handling

As an event-subscriber operator,
I want delivery semantics and poison handling to be explicit and enforced,
So that subscriber failures cannot become infinite retry storms or hidden data-loss paths.

**Requirements coverage:** Primary ownership of FR34's at-least-once/unordered delivery, poison/dead-letter, and bounded in-memory deduplication slice; primary NFR6 delivery semantics, supporting NFR2 tenant isolation, NFR5 bounded metadata, and NFR16 persisted evidence. Supports the later UX-DR29 and UX-DR39 recovery journey without owning their UI implementation.

**Architecture constraints:** AD-6, AD-8, AD-10, and AD-12. Persisted `MessageId` is deduplication identity, aggregate `SequenceNumber` is never global order, poison evidence is tenant-scoped and support-safe, and production acceptance requires durable broker/state evidence.

**UX coverage:** No primary UX-DR ownership. This story supplies the bounded dead-letter count, oldest age, visible tenant/domain scope, failure category, retryability, and stable action identity that Story 7.19 must present; it never supplies raw payloads or a success claim for an accepted recovery attempt.

**Dependencies:** Stories 4.1 and 4.4 for stable event identity and committed-publication recovery, and Stories 5.2 and 5.4 for protected tenant-scoped Admin reads. Subscriber poison handling remains distinct from producer publication-drain recovery.

**Current reconciliation:** Story 7.1 remains backlog. DAPR components and a sample subscription already configure dead-letter topics, producer drain exhaustion can publish dead-letter records, Admin dead-letter query/action scaffolding exists, and `EventStoreDomainEventProcessor` deduplicates through marker stores with in-progress deferral. The default in-memory marker store remains unbounded, and no single production-proven subscriber contract currently binds retry/max-age exhaustion, durable poison evidence, acknowledgement, and bounded marker retention end to end.

**Acceptance Criteria:**

**Given** EventStore domain events are published and subscribed
**When** the public delivery contract and deployment guidance are inspected
**Then** they state that delivery is at-least-once and unordered, deduplication uses persisted `MessageId`, and `SequenceNumber` is meaningful only within the addressed aggregate/domain semantics
**And** CloudEvent id, envelope identity, retry acknowledgement, and dead-letter topic conventions agree across Client contracts, DAPR subscriptions/components, samples, and production deployment templates.

**Given** the same completed event is delivered more than once
**When** the production subscriber processor acquires its marker
**Then** the first successful logical handling durably completes one marker and every exact redelivery is an acknowledged no-op with zero handler side effects
**And** conflicting content for the same message identity fails closed or enters the approved poison path rather than being treated as an exact duplicate.

**Given** a duplicate arrives while the first attempt is still active
**When** marker admission executes
**Then** the duplicate remains retryable or deferred and cannot run handlers concurrently with the active owner
**And** cancellation, handler failure, marker-store failure, or lost completion response follows an explicit release/reconcile policy that never converts ambiguity into a second successful side effect.

**Given** the in-memory marker implementation is selected for development or tests
**When** completed and abandoned entries exceed configured retention time or count
**Then** deterministic expiry/compaction keeps the collection at or below its validated numeric capacity while preserving active-owner safety
**And** boundary, concurrent-acquire, completion, failure-release, expiry, and capacity-pressure tests prove no unbounded growth or premature active-entry eviction; documentation states that it is not durable production deduplication evidence.

**Given** subscriber processing repeatedly fails or exceeds the configured maximum delivery attempts or age
**When** the broker/subscription exhaustion boundary is reached
**Then** the message is acknowledged from the live subscription only after the configured tenant/domain dead-letter path durably accepts its poison record, or remains retryable when that transfer is unproven
**And** timeout, cancellation, dead-letter publication failure, duplicate exhaustion, and restart cannot lose the original live message or create multiple logical poison records.

**Given** a poison record is created
**When** its persisted/broker contract is inspected
**Then** it retains stable message/correlation/causation identity, visible tenant/domain/aggregate scope, original sequence/timestamp, attempt count, first/last failure time, bounded failure category/reason, source topic, and retryability without changing source event identity
**And** raw payloads, protected bytes, tokens, secret values, decoded claims, stack traces, arbitrary exception messages, and cross-tenant discovery data are absent from logs and operator-facing evidence.

**Given** poison evidence is queried or counted for later Admin recovery
**When** tenant and permission filtering executes
**Then** count, oldest age, category, and item metadata include only the caller's authorized visible scope and use opaque bounded continuation state
**And** missing, denied, malformed, or unavailable storage fails closed without confirming whether hidden tenant/domain/message records exist.

**Given** a poison message is later retried, skipped, or archived by an authorized audited Admin journey
**When** this story's backend contract is consumed
**Then** the action uses stable tenant/message identity, is idempotent under duplicate requests, returns accepted or terminal non-success rather than fabricated completion, and exposes authoritative end-state evidence for later confirmation
**And** retry never bypasses normal deduplication, identity validation, upcasting, authorization, or handler semantics and archive/skip never deletes the immutable source event.

**Given** Story 7.1 completion is requested
**When** duplicate, active duplicate, out-of-order, late, conflicting, handler-failure, retry/max-age exhaustion, dead-letter-transfer failure, restart, marker-capacity, cross-tenant denial, and recovery-contract scenarios run through the production subscriber, marker store, DAPR subscription, broker, dead-letter store/topic, and persisted readback
**Then** handler effects, marker state, live/dead-letter acknowledgement, attempt evidence, and tenant-scoped metadata match the single-delivery baseline with no lost or multiply handled event
**And** focused Client/Server/Admin contract tests, structured DAPR configuration tests, a real-sidecar/broker lane, and Release build pass with no unexpected skips, warnings, errors, or leaked processes.

**Audit acceptance addition (2026-11-20).** Publish two events from separate aggregates in the same tenant and domain with equal correlation IDs and sequence numbers and distinct persisted message IDs. Capture the emitted CloudEvents metadata, feed both deliveries and a repeat of the first through a subscriber, and assert two distinct durable handling effects. Use the received source and ID for the external subscriber example in Story 5.9. Retain subscription scoping and the existing processor's persisted-message identity contract.

### Story 7.2: Admin Claims Normalization

As an administrator,
I want Admin claims normalized exactly like gateway claims,
So that missing or malformed tenant and permission input cannot widen access.

**Requirements coverage:** Primary ownership of FR34's Admin claims-normalization slice and NFR2's Admin tenant-isolation slice; supporting NFR1 fail-closed authorization. Supports UX-DR27, UX-DR28, and UX-DR38 at the authorization contract boundary without owning their UI implementation.

**Architecture constraints:** AD-3, AD-10, and AD-12. Application identity and current tenant authorization precede disclosure, canonical normalized claims are shared rather than reinterpreted per controller, and denial proof includes production-host behavior rather than only transformation-unit tests.

**UX coverage:** No primary UX-DR ownership. This story supplies bounded denied/authorized context to Story 7.19; denied responses must not confirm resource existence, enumerate hidden tenant claims, echo tokens, or expose decoded JWT content.

**Dependencies:** Stories 5.2–5.5 for Admin endpoint authorization, tenant filtering, authentication guards, support-safe responses, and internal trust boundaries.

**Current reconciliation:** Story 7.2 remains backlog. `AdminClaimsTransformation` and Admin authorization policies are registered and tested, but the transformation derives roles mainly from already-normalized `eventstore:*` claims and does not share the gateway's parsing of `tenants`, `permissions`, `tenant_id`/`tid`, and subject identity. Early role-based idempotency and controller-local first-tenant resolution can also leave normalization and scope behavior inconsistent, so existing partial code is not completion evidence.

**Acceptance Criteria:**

**Given** gateway and Admin hosts receive the same authenticated principal
**When** raw `tenants`, `permissions`, `domains`, `tenant_id`/`tid`, `sub`, roles, and existing `eventstore:*` claims are normalized
**Then** both hosts use one shared canonical parsing/validation contract and produce equivalent normalized tenant, permission, domain, and name-identifier claims
**And** Admin-role derivation consumes only that normalized result rather than a controller-specific interpretation of raw JWT values.

**Given** a source claim is a JSON string array, a space-delimited value, repeated claim values, or an already-normalized value
**When** normalization executes
**Then** valid non-empty items are canonicalized, deduplicated ordinally, bounded by the approved count/length limits, and emitted once without changing the authenticated source identity
**And** malformed JSON, wrong JSON shape, null, blank, control/non-ASCII, reserved-delimiter, oversized, or over-count values do not fall back into broader authorization and produce only support-safe diagnostics.

**Given** an authenticated principal has no valid normalized tenant scope and is not a valid global administrator
**When** Admin role derivation or a tenant-scoped query/action executes
**Then** no `ReadOnly`, `Operator`, or tenant-wide role is inferred solely from authentication, malformed claims, or unrelated permissions and access is denied before data/state lookup
**And** an absent requested tenant never means all tenants or silently selects an arbitrary first tenant.

**Given** an authenticated principal has normalized permissions and tenant scope
**When** Admin roles are derived
**Then** `ReadOnly`, `Operator`, and `Admin` follow the single explicit permission/global-administrator mapping and least-privilege precedence defined by the shared contract
**And** unrelated permission strings, case/lookalike variants, boolean-like strings, caller-supplied Admin flags, or malformed role arrays cannot elevate privilege.

**Given** a principal contains a trusted global-administrator claim
**When** global scope is granted
**Then** the accepted issuer/schema/value and algorithm-authenticated provenance meet the production authentication policy and the normalized Admin role is idempotent
**And** `global_admin`, role aliases, or arrays from an untrusted/malformed representation do not become authority merely because their text resembles an accepted value.

**Given** normalization runs multiple times or across multiple authenticated identities
**When** existing canonical claims or Admin roles are present
**Then** the result remains idempotent, contains no duplicate or contradictory authority claims, and cannot skip validation merely because one target claim already exists
**And** unauthenticated identities remain unchanged and can never receive normalized authorization claims.

**Given** a same-tenant, cross-tenant, missing-tenant, multi-tenant, malformed-tenant, missing-permission, unrelated-permission, operator, and valid-global-admin request reaches each representative Admin query and mutation policy
**When** authorization and tenant filtering execute
**Then** only the allowed scope reaches the service/state boundary and every denied case performs zero protected lookup or mutation
**And** denial returns the same bounded status/category and ULID-safe correlation contract without resource-existence confirmation, authorized-tenant enumeration, raw claim values, tokens, or stack traces.

**Given** Story 7.2 completion is requested
**When** shared normalizer contract tests, gateway/Admin parity fixtures, transformation idempotency tests, every claim-shape boundary, controller/filter integration tests, production authentication-host tests, and cross-tenant negative tests run
**Then** normalized claims, derived roles, authorization outcomes, downstream call counts, and tenant-scoped results match the canonical least-privilege matrix
**And** affected Admin.Server, gateway, host, and Release builds pass with warnings-as-errors and no unexpected skips.

### Story 7.3: State-Mutating Admin Audit

As an operator,
I want every state-mutating Admin action attributable,
So that privileged changes can be audited without exposing sensitive data.

**Requirements coverage:** Primary ownership of FR34's Admin mutation-audit slice and NFR16's persisted Admin-audit evidence; supporting NFR1–NFR2 fail-closed authorization and tenant isolation and NFR15 honest outcomes. Supports UX-DR17, UX-DR38–UX-DR40 without owning their UI implementation.

**Architecture constraints:** AD-10 and AD-12. Current authentication/authorization and canonical validation precede mutation, durable audit admission precedes side effects, and HTTP or log output alone cannot prove an attributable terminal outcome.

**UX coverage:** No primary UX-DR ownership. This story supplies support-safe audit identity, actor, action, scope, accepted/terminal state, time, and reason evidence to Story 7.19; it never returns raw request/response bodies, event or read-model payloads, tokens, decoded claims, secrets, provider internals, or stack traces.

**Dependencies:** Story 7.2 for canonical actor/tenant/permission claims and Stories 5.2–5.5 for fail-closed Admin authorization and support-safe boundary behavior.

**Current reconciliation:** Story 7.3 remains backlog. `HttpContextAdminAuthContext` and a crypto-shredding-specific persisted audit path provide useful foundations, but no shared durable audit protocol or complete mutation inventory covers projection, snapshot, recovery/dead-letter, tenant/access, consistency, storage, and settings actions. Controller logs and operation-specific audit IDs do not satisfy the universal persisted end-state requirement.

**Acceptance Criteria:**

**Given** Admin routes, typed clients, services, and background continuations are inventoried
**When** mutation coverage is classified
**Then** every implemented state-changing operation has one canonical action name, tenant/scope and safe target identity, required permission, mutation owner, evidence source, and shared audit integration point
**And** read-only operations, deferred `501` routes, and background reconciliation are explicitly classified so no mutation is omitted or counted twice.

**Given** an authenticated Admin mutation request passes canonical validation and current authorization
**When** it is admitted
**Then** a durable audit intent with stable operation/audit identity is persisted and read back before any business side effect, containing authenticated subject, tenant/scope, action, safe target identity, permission context, ULID-safe correlation, request time, and `Accepted` state
**And** duplicate requests with the same operation identity converge on the same intent/result rather than creating repeated side effects or unrelated audit records.

**Given** authentication, authorization, tenant scope, or validation denies a mutation
**When** the request terminates
**Then** a bounded denial audit is persisted when the trusted audit boundary is available, records no protected-state lookup or existence conclusion, and uses the same safe action/correlation taxonomy
**And** audit content excludes raw claims, token material, submitted payloads, hidden tenant/resource identifiers, validation secrets, arbitrary exception text, and stack traces.

**Given** audit-intent persistence is unavailable, denied, malformed, times out, or cannot be read back
**When** a mutation would otherwise start
**Then** the mutation fails closed with zero downstream business calls and a support-safe unavailable/indeterminate response
**And** logging cannot substitute for the missing durable intent or allow an operator override through an untrusted request flag.

**Given** the business mutation succeeds, fails, is cancelled, remains accepted/pending, or has an ambiguous response
**When** audit terminalization runs
**Then** the record conditionally advances through the closed approved states with occurred/completed time, bounded reason code, and authoritative evidence reference while preserving the original actor, action, scope, and correlation
**And** only read-back-proven terminal state is reported as succeeded; post-side-effect audit ambiguity returns accepted/indeterminate and enters bounded reconciliation rather than falsely reporting success or retrying the mutation as fresh work.

**Given** a process crashes or loses its response after audit admission or mutation execution
**When** retry/recovery examines the stable operation identity
**Then** it reads the durable intent and authoritative business evidence, resumes only missing safe work, and terminalizes one audit history without duplicating the logical mutation
**And** abandoned accepted/indeterminate records remain discoverable with age/reason evidence and cannot silently disappear through TTL or compaction before the approved retention boundary.

**Given** multiple hosts race the same or conflicting Admin mutation
**When** audit and business admission execute
**Then** conditional writes/fencing serialize the stable operation identity, record the winning disposition, and preserve separate attributable conflicts where identities differ
**And** no loser overwrites a newer terminal audit, changes the recorded actor/scope/action, or applies the business mutation after losing authority.

**Given** authorized operators query audit evidence
**When** filtering, paging, retention, export, or tenant-scoped access runs
**Then** results are immutable or append-preserving, bounded, ordered by stable time/id, tenant-filtered before data access, and expose only approved safe fields and opaque pagination
**And** denied, unavailable, corrupt, or cross-tenant cases fail closed without revealing record existence, audit contents, cursors, ETags, provider keys, or storage details.

**Given** Story 7.3 completion is requested
**When** every mutation in the closed inventory is exercised for authorized success, accepted/pending, domain failure, validation failure, denial, cancellation, audit-intent outage, post-side-effect ambiguity, duplicate request, multi-host race, crash/resume, and cross-tenant access
**Then** persisted business state and durable audit intent/terminal history agree on actor, tenant, action, outcome, evidence, and correlation, with zero mutation whenever preflight audit or authority is unproven
**And** focused Admin.Server/CLI contract tests, production-host integration tests, real state-store readback, redaction/leakage tests, and Release build pass with no unexpected skips or warnings.

### Story 7.4: Honest Deferred Admin Operations

As an administrator,
I want unavailable operations represented honestly,
So that backup, restore, import, compaction, and other deferred capabilities cannot appear to run or succeed.

**Requirements coverage:** Primary ownership of FR34's deferred-Admin-operation slice, NFR15, and UX-DR22. Supporting NFR1–NFR2 ensure capability responses never bypass authentication or tenant scope.

**Architecture constraints:** AD-10 and AD-21. Authorization remains fail closed, `Admin.UI` remains the single eventual presentation host, and restore/import actions stay hidden, and backup/compaction routes show only read-only tracking. A retained deferred endpoint returns the typed `501` only after authentication, tenant authorization and bounded request validation. Denials and invalid requests keep their ordinary safe responses.

**UX coverage:** Primary UX-DR22. Every visible deferred affordance uses the exact message **“Unavailable in this release.”** plus tracking context only; fake forms, submit buttons, progress, job creation, optimistic toasts, or synthetic completion evidence are forbidden.

**Dependencies:** Story 7.2 for canonical authorized/denied scope behavior. Story 7.3 audit is not invoked because a deferred route must perform no state mutation; any future implementation must separately adopt its audit contract.

**Current reconciliation:** Story 7.4 remains backlog. Several services already return typed `Deferred` results and some routes return `501`, but backup and compaction pages still render detailed forms and “Submit Deferred Request” controls, some clients accept HTTP success with `Success=false`, and copy is inconsistent with UX-DR22's exact message. Existing defensive behavior is partial and the rendered fake workflows directly contradict the confirmed UX contract.

**Acceptance Criteria:**

**Given** Admin.Server, Admin.UI, Admin.Cli, typed-client, configuration, and documentation surfaces are inventoried
**When** the deferred-capability matrix is generated
**Then** every unavailable operation names its route/control, authorization policy, canonical dashboard destination, tracking artifact, UI disposition, server disposition, and owning future story
**And** the closed inventory includes backup creation/validation/restore, stream import/export where not truly implemented, compaction, manual snapshot work until its authorized implementation lands, health-history gaps, GDPR erasure, interactive OIDC login, aggregate test kit, REST generator hardening, and every other discovered mock/deferred action.

**Given** an unavailable operation has no useful read-only tracking context
**When** the UI is rendered
**Then** its action, form, dialog, route entry, and command-palette item are hidden by default
**And** direct legacy navigation resolves to Deferred & Backlog or an explicit unsupported state rather than rendering a second workflow or an empty actionable shell.

**Given** an unavailable operation has useful visible history or tracking context
**When** its canonical surface is rendered
**Then** history is read-only, the action is disabled or absent, and the exact resource-backed whole string “Unavailable in this release.” appears with its approved tracking identifier/link
**And** no input form, file picker, acknowledgement checkbox, confirmation dialog, “submit deferred request,” fake job, progress state, or success-capable control is rendered.

**Given** an authenticated authorized caller reaches a retained deferred server route directly
**When** the request passes authentication, tenant authorization, and bounded validation
**Then** the route returns HTTP `501 Not Implemented` with the canonical typed reason code, exact safe message, correlation, and tracking context and performs zero EventStore, DAPR, broker, provider, audit-admission, or background-job mutation
**And** HTTP `200`, `202`, a synthetic operation id, `Success=false` inside a success response, or a deferred job record cannot substitute for `501`.

**Given** an unauthenticated, unauthorized, cross-tenant, malformed, or oversized request targets a deferred route
**When** boundary processing runs
**Then** authentication/authorization/validation fails before capability disclosure according to the canonical security policy and no downstream service executes
**And** the response never confirms hidden resource existence, echoes submitted content, reveals raw claims, or changes denial into `501` merely because the operation is unavailable.

**Given** UI/client code receives `501`, denial, not-found, cancellation, timeout, malformed response, or service unavailability
**When** it maps the outcome
**Then** it renders the exact unavailable or applicable safe non-success state and preserves focus/selection without any accepted, pending, successful, retrying, or completed indication
**And** notifications, local state, stale job history, or an upstream `Success=true` payload cannot override the matrix's deferred classification.

**Given** GDPR erasure, Admin OIDC, aggregate test-kit, and generator-hardening planning artifacts are visible in Deferred & Backlog
**When** an operator inspects them
**Then** only description, status, dependency/risk summary, and tracking context are available and no runtime action is offered
**And** completion of Stories 7.15–7.18 remains planning completion only and grants no implementation or mutation authority.

**Given** a deferred capability is proposed for implementation in a later release
**When** its status changes
**Then** an explicitly approved implementation story updates server behavior, typed contracts, UI matrix, audit/security integration, documentation, and positive production-path evidence atomically
**And** deleting a `501`, enabling a hidden control, or changing copy alone cannot promote the capability to implemented.

**Given** Story 7.4 completion is requested
**When** automated route/control inventory scans and focused Admin.Server/Admin.UI/Admin.Cli tests exercise every matrix row, legacy deep link, direct endpoint, role/tenant case, malformed input, and response category
**Then** restore/import actions are hidden and backup/compaction history is read-only. On retained deferred endpoints, boundary failures keep their ordinary safe responses and only a request that passes authentication, tenant authorization and validation receives the approved typed `501`. Downstream service, audit and provider calls remain zero
**And** fake forms, deferred-submit controls, synthetic operation identifiers, optimistic completion copy, and noncanonical messages are absent from source/rendered output while affected Release builds pass.

### Story 7.5: Shared Typed Admin Client

As an Admin surface developer,
I want one shared typed Admin client boundary,
So that UI and tools do not duplicate transport mapping or bypass authorization and evidence semantics.

**Requirements coverage:** Primary ownership of FR34's shared Admin client-boundary slice and NFR14's Admin consumer-only boundary; supporting NFR12 additive compatibility and NFR15 honest unavailable outcomes. Supports UX-DR24–UX-DR30 and UX-DR38 at the typed-contract boundary without owning their UI implementation.

**Architecture constraints:** AD-3, AD-4, AD-10, and AD-21. Admin UI/CLI are consumers of one platform-owned typed client/contract package, transport and security remain host-owned, and interactive UI hosts gain no generated or hand-written per-message MVC command/query controllers.

**UX coverage:** No primary UX-DR ownership. The client preserves authoritative evidence/provenance, accepted versus terminal state, typed denial/unavailable/cancellation outcomes, bounded validation details, audit correlation, and opaque paging; Story 7.19 owns presentation.

**Dependencies:** Stories 7.2–7.4 for canonical claims/denial behavior, durable mutation-audit evidence, and the deferred-operation `501` contract.

**Current reconciliation:** Story 7.5 remains backlog. `Admin.Abstractions` contains server service contracts, but Admin.UI registers many feature-specific HTTP wrappers while Admin.Cli owns a separate `AdminApiClient` and constructs `HttpClient` per command. URL construction, serialization, error mapping, disposal, authentication, and cancellation behavior are duplicated; a named `AdminApi` client alone is not the shared typed boundary required here.

**Acceptance Criteria:**

**Given** supported Admin.Server endpoints and consumers are inventoried
**When** the shared client contract is defined
**Then** one reusable package exposes a single composition root and bounded typed feature facets for health, commands, streams/events, projections, tenants/access, topology, storage/snapshots, recovery/dead letters, audit, backlog, and settings
**And** every implemented route has exactly one request/response/result mapping while deferred routes remain represented only through the Story 7.4 unavailable contract.

**Given** Admin.UI or Admin.Cli performs a supported operation
**When** its dependency graph and source are inspected
**Then** it calls the shared typed client/facet and does not construct endpoint URLs, serialize request bodies, deserialize responses, parse `ProblemDetails`, or instantiate/dispose operation-local `HttpClient` itself
**And** existing UI `Admin*ApiClient` wrappers and CLI `AdminApiClient` mappings are removed or reduced to compatibility adapters that delegate without independent transport semantics.

**Given** host composition configures the shared client
**When** base address, authentication, DAPR service invocation, timeout, correlation, and resilience handlers are assembled
**Then** those concerns are injected once through `IHttpClientFactory`/platform registration in the consuming host with the approved handler order and caller cancellation propagation
**And** bearer tokens, DAPR app-id/api-token headers, inbound forwarding, retry policy, or environment-specific addresses cannot be set ad hoc by a page or command.

**Given** success, accepted/evidence-pending, validation, denial, not-found, conflict, deferred `501`, throttled, cancelled, timeout, unavailable, malformed, and unknown responses occur
**When** the client maps them
**Then** each becomes one closed typed outcome preserving only approved status, reason code, retryability/`Retry-After`, safe validation fields, audit/correlation identity, authoritative evidence/provenance, and opaque paging metadata
**And** HTTP `200`/`202`, an ETag, SignalR, a non-null payload, or a local exception never becomes confirmed business success without the required authoritative terminal evidence.

**Given** an error body is malformed, oversized, non-JSON, secret-bearing, or contains unknown extensions
**When** client diagnostics are produced
**Then** body reads, extension counts, field lengths, and logging are bounded; only allow-listed safe fields survive; and the original status/category/correlation remain usable when valid
**And** raw bodies, tokens, decoded claims, payloads, protected metadata, cursors, ETags, provider endpoints/credentials, arbitrary exception text, and stack traces are never returned or logged as operator detail.

**Given** tenant, identifier, filter, paging, and mutation inputs are supplied
**When** request construction runs
**Then** typed models enforce required shape/size, URI segments and query values are encoded once, continuation values remain opaque, and cancellation reaches the transport and server
**And** invalid input performs zero HTTP calls, raw payload is not echoed in validation, and EventStore ULIDs are never described or parsed as GUIDs.

**Given** a mutation is submitted through the shared client
**When** accepted and later evidence is queried
**Then** stable operation/audit/correlation identity permits polling or explicit refresh without resubmission and the client keeps `Accepted`, `EvidencePending`, terminal success, and terminal non-success distinct
**And** duplicate polling is side-effect free and cancellation/disconnection does not trigger a second mutation.

**Given** existing Admin consumers and packages upgrade
**When** compatibility and migration tests run
**Then** approved public models remain additive or use the documented compatibility adapter/version boundary, UI and CLI resolve the same contract package, and Debug/source and Release/package modes expose equivalent behavior
**And** Server service interfaces, domain contracts, or generic EventStore gateway APIs are not collapsed into the Admin HTTP client or broken incidentally.

**Given** Story 7.5 completion is requested
**When** route-to-method inventory tests, transport-handler tests, contract serialization tests, every outcome/error case, authentication/correlation propagation, cancellation, UI/CLI composition, duplicate-mapping scans, package/API compatibility, and representative real-host calls run
**Then** all Admin UI/CLI HTTP traffic traverses the one shared typed boundary with equivalent safe results and no duplicate request/response mapping remains
**And** Admin.Abstractions/client, Admin.Server, Admin.UI, Admin.Cli, and Release builds pass with warnings-as-errors and no unexpected skips.

### Story 7.6: OpenBao-Backed DAPR Secret Store

As a production operator,
I want operational and application secrets resolved through an OpenBao-backed DAPR component,
So that applications remain provider-independent and Kubernetes Secrets are not the system of record.

**Requirements coverage:** Primary ownership of FR34's OpenBao-backed production secret-store, DAPR Secrets API, and bootstrap-only Kubernetes Secret slice; primary NFR4 for committed-secret exclusion and NFR17-C1 for operational secrets. Supports NFR16 with real-provider evidence.

**Architecture constraints:** AD-9, AD-10, AD-12, and AD-24. The deployment overlay owns one canonical `openbao` component and value-free secret contract; applications use DAPR only; configuration, scopes, policies, readiness, rotation, and tests change as one coherent slice.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**UX coverage:** No primary UX-DR ownership. Topology/Settings may expose only component readiness, logical configuration key, non-secret generation, last successful refresh, and bounded failure category. UX-DR16 and UX-DR38 support-safety applies: no secret value, token path/content, policy content, provider response, or stack trace is rendered.

**Dependencies:** Stories 5.6–5.9 for AppHost/DAPR topology parity, production component/ACL enforcement, drift tests, and operator documentation. This operational secret store neither depends on nor authorizes Epic 8's payload-protection engine or production cryptographic key-custody backend.

**Current reconciliation:** Story 7.6 remains backlog. The repository has DAPR `GetSecretAsync` usage for the idempotency digest key, but no canonical `openbao` component, secret contract, AppHost resource, per-app secret scopes, policy artifacts, readiness gate, or real OpenBao-through-DAPR test. Current Kubernetes documentation recommends Kubernetes Secrets as the primary store and Azure guidance selects Key Vault/managed identity, contradicting AD-24's production posture rather than proving it.

**Current reconciliation (2026-11-29):** Backlog. Architecture spine finalized (`architecture.md`, `status: final`) with three Story 7.6 updates:
1. **Path C1 retirement (`sprint-change-proposal-2026-11-29-readiness-decisions.md`):** The `2026-11-01` Story 4.16 in-`daprd` HMAC erasure-capability verifier custody requirement below is retired in favor of Path C1 PostgreSQL DB-role isolation (Story 5.7) and the `sourceErasurePending` trigger gate (AD-5).
2. **AD-28 / AD-24 dedicated key custody (`2026-11-29` Decision 2a):** Platform deployment and Security own `deploy/dapr/openbao-secret-contract.yaml` entries, least-privilege signing-private vs verification-only public key grants, and rotation for the dedicated asymmetric actor execution-context and gateway-proof keypairs implemented by EventStore in Story 5.7.
3. **AD-36 / AD-26 OIDC & bootstrap credentials (`2026-11-29` Decision 3b):** Platform deployment and Security own OpenBao secret-contract custody and rotation for the provider-neutral production OIDC workload client credentials (`Authentication:WorkloadIssuer` for EventStore and trusted-effect submitters) and the global-administrator bootstrap credential consumed by `Hexalith.Tenants`.

**Acceptance Criteria:**

**Given** the dedicated AD-28/AD-24 asymmetric actor execution-context and gateway-proof keypairs and the provider-neutral AD-36 OIDC workload client and bootstrap credentials
**When** `deploy/dapr/openbao-secret-contract.yaml` and per-app OpenBao policies are validated
**Then** each asymmetric issuer app holds least-privilege access only to its own signing private key while receivers hold verification-only public material (so no verifier can mint a context or proof), and each workload client and bootstrap credential is scoped strictly to its consuming app ID
**And** the retired `2026-11-01` Story 4.16 in-`daprd` HMAC erasure verifier requires no key distribution (superseded by Path C1 DB-role isolation and the PostgreSQL `sourceErasurePending` trigger gate).

**Given** the production secret inventory is defined
**When** `deploy/dapr/openbao-secret-contract.yaml` is validated
**Then** each logical secret records its store-relative name, embedded map keys/value shape, consumer app IDs, dependent component/host, `startup-only` or `runtime-required` lifecycle, matching OpenBao policy path, rotation unit, and runtime generation/cache/overlap bounds without containing a value
**And** missing/extra consumers, duplicate logical names, incompatible shapes, unbounded cache/rotation data, or secret-like values fail validation.

**Given** deployment overlays compose the DAPR secret store
**When** structured manifests are inspected
**Then** exactly one singleton component is named `openbao`, uses `type: secretstores.hashicorp.vault`, `version: v1`, `vaultValueType: map`, and `vaultKVUsePrefix: true`, and the production DAPR runtime uses the qualified immutable Story 3.21 runtime/profile inputs and approved Builds catalog
**And** the overlay alone supplies environment-specific `vaultAddr`, `enginePath`, `vaultKVPrefix`, TLS metadata, component scopes, and policy bindings; applications and dependent component files author no competing copy.

**Given** production OpenBao transport and bootstrap are configured
**When** manifests, parameters, and runtime metadata are inspected
**Then** non-development profiles use HTTPS with certificate verification, prefer `vaultTokenMountPath` backed by a least-privilege projected token file, and keep the bootstrap token, DAPR API token, and TLS trust inputs uncommitted and outside the DAPR/OpenBao lookup cycle
**And** inline `vaultToken`, disabled TLS verification, plaintext token/config values, logged bootstrap material, or a dependency on the secret store to obtain its own bootstrap input fails deployment validation.

**Given** no approved projected/mounted bootstrap mechanism exists for a target platform
**When** a Kubernetes Secret exception is used
**Then** the documented exception names the exact bootstrap credential, consumer, reason, custody/rotation process, and removal trigger and contains no downstream application, database, broker, signing, operational, or payload-protection secret
**And** every other Kubernetes/DAPR secret-store grant is default-deny; automatic `kubernetes` stores have `defaultAccess: deny` and no application can retrieve from them absent a separately approved exact-key bootstrap exception.

**Given** state-store, pub/sub, or other DAPR components require credentials
**When** their production YAML is rendered
**Then** each value comes from `secretKeyRef` with `auth.secretStore: openbao`, maps exactly to the canonical contract, and its consuming component is covered by the least-privilege component/OpenBao scopes
**And** environment placeholders, Kubernetes application secrets, inline values, extra grants, and contract/scope/policy drift fail the same deployment gate.

**Given** an application requires a runtime logical secret
**When** its EventStore-owned provider retrieves it
**Then** injected `DaprClient.GetSecretAsync("openbao", logicalName, ...)` requests one approved map, validates exact keys/value shapes and required non-secret generation, zeroes/discards replaced sensitive buffers where applicable, and propagates cancellation
**And** application code imports no OpenBao/Vault SDK, performs no provider HTTP call, uses no `BulkGetSecret`, does not pin serving-path `metadata.version_id`, persists no value, and has no plaintext/alternate-provider fallback.

**Given** startup-only components or runtime-required consumers depend on secrets
**When** startup, refresh, expiry, missing/denied/malformed lookup, store outage, or generation mismatch occurs
**Then** each host validates its declared contract through DAPR before readiness; successful runtime values live only in memory for a cataloged `maxAge` shorter than rotation overlap; failed refresh disables the dependent operation and keeps readiness false until a bounded successful recheck
**And** consumers never merge generations, use expired values, claim ready from stale/unknown evidence, disclose values, or let a noncritical fake satisfy production readiness.

**Given** a planned runtime secret rotation occurs
**When** publish-overlap-acknowledge-revoke executes
**Then** the new OpenBao map generation is published, old/new credentials overlap, every runtime consumer acknowledges the new generation while ready, every startup-only component completes controlled sidecar rollout/initialization, and only then is old material revoked
**And** failure before full acknowledgement retains the old credential and rolls back by publishing a restored generation; early revocation, automatic token-reload assumptions, mixed-generation use, or acknowledgement inferred only from time is forbidden.

**Given** the OpenBao component bootstrap token rotates
**When** replacement is required before expiry or after compromise
**Then** the platform performs a controlled DAPR sidecar rollout/restart with the replacement bootstrap input, keeps readiness false until component initialization and declared secret validation succeed, and then revokes the prior token
**And** documentation does not claim automatic Vault-token renewal/reload unsupported by the component.

**Given** local development composes the dependency
**When** the Aspire resource graph starts
**Then** it provisions a pinned official OpenBao container, provides bootstrap through an Aspire secret parameter or protected temporary token file, health-checks it, waits before dependent sidecars, and scopes the canonical component only to consumers that require it
**And** development mode is labeled non-production and its token/value never appears in tracked files, command output, logs, traces, screenshots, or evidence artifacts.

**Given** production target documentation is rendered
**When** Kubernetes, progression, security, troubleshooting, and Azure Container Apps guidance is reviewed
**Then** it consistently names OpenBao/DAPR as the conforming production operational/application secret path and limits Kubernetes Secret use to the bootstrap exception
**And** Azure Container Apps managed DAPR is explicitly nonconforming until a separately approved profile proves OpenBao component support and equivalent secret-scope enforcement; Key Vault guidance cannot silently satisfy AD-24.

**Given** Story 7.6 completion is requested
**When** AppHost graph tests, structured contract/component/scope/policy/YAML validation, tracked-secret scans, application retrieval/cache/readiness/rotation tests, negative missing/denied/malformed/expired/cross-app cases, and a real pinned OpenBao instance accessed only through DAPR run
**Then** a seeded non-production secret is retrieved only by allowed consumers, dependent components initialize, readiness and rotation follow the contract, denied consumers learn no value/existence, and all evidence is value-free
**And** documentation validation and affected Release builds pass with no unexpected skips; fakes, LocalDev stores, direct Vault clients, Kubernetes application secrets, or Epic 8 key-custody tests cannot substitute for the real-provider lane.

**Shared-host reconciliation (2026-10-20):** Platform composes the value-free secret-contract instance and singleton logical OpenBao role; EventStore retains AD-24 retrieval, readiness, scopes and rotation semantics. Any physical-name injection into canonical `openbao` requires explicit EventStore/Platform architecture reconciliation before hosted enrollment. Broker-lab rotation supports but never completes Story 7.6 or the production OpenBao server/security gate.

### Story 7.7: Readiness And DAPR App-Health

As an operator,
I want explicit readiness and DAPR app-health behavior,
So that orchestration removes unhealthy traffic without weakening endpoint authorization.

**Requirements coverage:** Primary ownership of FR34's readiness and DAPR app-health slice; primary NFR17-C2 for probe and app-health hardening and supporting NFR1 fail-closed authorization and NFR16 real-host evidence.

**Architecture constraints:** AD-9, AD-10, AD-12, and AD-16. AppHost, sidecar options, deployment annotations, host endpoints, and tests form one topology contract; `/health`, `/alive`, and `/ready` are the only anonymous endpoints.

**UX coverage:** No primary UX-DR ownership. Overview/Topology may consume only support-safe component name, healthy/degraded/unhealthy state, observation time, and bounded reason; UX-DR12, UX-DR16, UX-DR24, and UX-DR38 prevent stale/unknown status from becoming a healthy or detailed-internal claim.

**Dependencies:** Stories 5.6–5.9 for runtime-topology and fail-closed alignment, plus Story 7.6 so required OpenBao/secret validation participates in readiness for hosts that consume it.

**Current reconciliation:** Story 7.7 remains backlog. `MapDefaultEndpoints` is present in several hosts, EventStore registers DAPR readiness checks, Admin host tests exercise the three probe paths, and domain-module sidecars enable app health at `/alive`. Main EventStore/Admin/UI/sample sidecars and publish overlays do not yet have one closed resource-to-probe/app-health matrix or complete parity evidence, so these partial foundations do not establish the requested topology-wide outcome.

**Acceptance Criteria:**

**Given** AppHost resources and deployment workloads are inventoried
**When** the probe/app-health matrix is validated
**Then** every EventStore, Admin.Server, Admin.UI, Sample UI/API, configured domain service, test subscriber, and other sidecar-backed application is classified by inbound traffic, required dependencies, `/health`/`/alive`/`/ready` ownership, DAPR app-health eligibility, and approved path
**And** no runtime or deployment resource is omitted, duplicated under a stale app id, or assigned a probe it does not actually map.

**Given** a platform host maps default endpoints
**When** `/alive`, `/ready`, and `/health` are called
**Then** `/alive` reports only process liveness, `/ready` evaluates exactly the host's traffic-critical dependencies, and `/health` returns the approved overall support-safe view
**And** checks are tagged consistently, an empty readiness predicate fails validation, and state store, pub/sub, config store, actor placement, sidecar, OpenBao/declared secrets, and downstream services participate only where the host truly depends on them.

**Given** DAPR app health gates inbound service invocation or pub/sub traffic
**When** sidecar options and deployment annotations are rendered
**Then** app health is enabled for every eligible receiver using the architecture-approved `/alive` path and consistent interval, timeout, and failure-threshold settings
**And** `/ready` is not used for DAPR app health where sidecar-dependent checks would create a feedback loop; outbound-only sidecars have an explicit tested exclusion rather than an accidental omission.

**Given** local AppHost and Docker/Kubernetes production topology are rendered
**When** resource references, `WaitFor`, health checks, sidecar arguments, and workload probes are compared
**Then** app ids, ports, paths, protocols, startup ordering, liveness/readiness/startup probes, and DAPR app-health settings match the closed matrix
**And** a missing/stale path, wrong port, absent sidecar flag, unsupported probe, or deployment-only/local-only resource fails topology validation before promotion.

**Given** fail-closed authentication and fallback authorization are enabled
**When** unauthenticated callers request the three probes and a representative protected endpoint on the same EventStore, Admin, UI/API, and domain host
**Then** only `/health`, `/alive`, and `/ready` are explicitly anonymous and support-safe while the protected endpoint returns the approved denial with zero data disclosure
**And** no default/fallback policy, middleware branch, DAPR ACL, or blanket anonymous metadata is weakened to restore probe reachability.

**Given** a probe dependency is healthy, degraded, unavailable, denied, timed out, malformed, or returns secret/provider detail
**When** endpoint classification and serialization run
**Then** liveness/readiness status and traffic eligibility follow the approved per-check criticality while output is bounded to check name, state, duration/time, and allow-listed reason code
**And** connection strings, endpoints with credentials, secret names/values, tokens, exception messages, stack traces, component configuration, or cross-tenant data are not returned or logged above the approved level.

**Given** an application becomes unhealthy or healthy again
**When** DAPR app-health polling reaches its configured threshold
**Then** the sidecar stops/resumes inbound traffic according to DAPR semantics without killing the application solely for one failed sample, and orchestration readiness independently reflects dependency recovery
**And** tests distinguish app-health traffic gating, pod/resource readiness, liveness restart eligibility, and dashboard observation rather than treating them as one status.

**Given** Story 7.7 completion is requested
**When** structured AppHost/sidecar/YAML/manifest tests, default-endpoint/tag tests, real authentication-host tests, dependency failure/recovery tests, and a live Aspire/DAPR lane exercise every matrix row
**Then** actual sidecar metadata/arguments and HTTP probe behavior match the declared topology, unhealthy traffic is gated, healthy traffic recovers, and protected endpoints remain denied throughout
**And** affected host and Release builds pass with no unexpected skips, warnings, leaked credentials, or leaked processes.

### Story 7.8: DAPR Resiliency

As an operator,
I want DAPR resiliency policies to cover the exact application and component targets used at runtime,
So that invocation and infrastructure failures have bounded, documented behavior.

**Requirements coverage:** Primary FR34-C8 and NFR17-C3 for the complete DAPR resiliency policy set. Supports NFR7 recovery safety and NFR16 runtime evidence.

**Architecture constraints:** AD-6, AD-9, and AD-12. AppHost/runtime app IDs and loaded resiliency targets remain one topology contract, retry safety depends on stable identities and recovery semantics, and YAML shape alone is not execution evidence.

**UX coverage:** No primary UX-DR ownership. Topology may display only loaded/unavailable status, target name/direction, policy name, and bounded configured values; UX-DR16 and UX-DR38 prohibit raw YAML, provider endpoints, credentials, or a green claim based only on a parseable file.

**Dependencies:** Stories 4.1–4.4 for stable identity/idempotency and publication recovery, Stories 5.6–5.9 for AppHost/DAPR parity, and Story 7.1 for bounded subscriber retry/dead-letter terminal behavior.

**Current reconciliation:** Story 7.8 remains backlog. Local and production resiliency YAML define retry, timeout, and circuit-breaker policies for `eventstore`, `pubsub`, and `statestore`, and tests validate basic references. The two files use materially different numeric policies, omit other runtime invocation targets such as Admin/domain services, and document effectively unbounded Kafka retries; no closed invocation-safety inventory or live transient/terminal/open-circuit proof establishes the required bounded behavior.

**Acceptance Criteria:**

**Given** runtime service invocations and DAPR component calls are inventoried from AppHost, code, configuration, and deployment overlays
**When** the resiliency target matrix is generated
**Then** every caller, exact app/component target, method/operation class, direction, idempotency/recovery identity, timeout owner, safe retry disposition, and terminal/dead-letter behavior is recorded
**And** conditional source/package resources, Admin/UI calls, EventStore-to-domain calls, state/config/secret stores, pub/sub inbound/outbound, actors, bindings, and any discovered target are included or explicitly excluded with a tested reason.

**Given** local and production resiliency YAML are parsed structurally
**When** policies and targets are validated against the matrix
**Then** every referenced retry, timeout, and circuit-breaker exists; every required current app/component id is targeted; and every target binds only policies approved for its operation class
**And** stale/unknown/missing app ids, orphaned policies, duplicate authority, misspelled direction, unsupported fields, empty target sets, or an unvalidated environment-only delta fails the topology check.

**Given** retry policies combine with component/provider retries
**When** effective behavior is calculated for Redis, PostgreSQL, RabbitMQ, Kafka, Azure Service Bus, OpenBao, and each supported production component
**Then** the total attempt count and maximum elapsed time have explicit finite numeric upper bounds accounting for multiplication, backoff, timeout, and broker/client defaults
**And** infinite/default-unknown provider retries, overflow, retry storms, unbounded max age, or comments that substitute for enforced configuration fail validation.

**Given** a non-idempotent or ambiguous mutation might be retried
**When** target safety is reviewed
**Then** retry is enabled only when stable EventStore operation/message identity, durable admission/fencing, and status/reconciliation semantics make re-execution safe; otherwise the policy uses zero retry or routes to polling/recovery
**And** HTTP/service invocation success, timeout, connection loss, or DAPR retry cannot create a fresh command identity, duplicate append/handler effect, repeated Admin mutation, or checkpoint advancement from ambiguous work.

**Given** transient, throttled, terminal, validation, authorization, not-found, conflict, timeout, cancellation, and malformed responses occur
**When** DAPR evaluates retry matching
**Then** only approved transient categories consume the bounded retry budget, `Retry-After`/backoff constraints are respected where supported, and terminal/security/client errors return without retry
**And** caller cancellation remains distinct from policy timeout, circuit-open remains a typed fast failure, and retries do not extend beyond the caller or operation deadline.

**Given** failures reach the circuit-breaker threshold
**When** closed, open, half-open, recovery, and recurrent-failure phases execute
**Then** request admission, half-open probe count, interval, open duration, and reset behavior match configured numeric policies and prevent a thundering herd
**And** circuit state does not erase durable recovery work, acknowledge poison/live messages prematurely, claim readiness, or expose internal failure bodies.

**Given** local and production profiles intentionally use different numeric policies
**When** parity validation runs
**Then** the same target/operation inventory and safety invariants apply, every delta is named with rationale and tested effective bounds, and production remains the release authority
**And** local settings cannot silently become a production overlay or make a production-only target invisible to validation.

**Given** application code performs a call covered by DAPR resiliency
**When** source and runtime traces are inspected
**Then** it makes one logical DAPR call and delegates retries to the approved layer unless an explicitly documented higher-level recovery loop uses a distinct durable identity and budget
**And** nested HTTP/library retry loops, timer retries, broker defaults, and DAPR policies are included in the effective bound rather than counted independently or ignored.

**Given** Story 7.8 completion is requested
**When** structured local/production YAML tests, AppHost/runtime target scans, provider effective-bound tests, and live DAPR scenarios exercise transient success, terminal response, timeout, cancellation, retry exhaustion, circuit open/half-open/recovery, broker outage, and state-store outage
**Then** actual attempt counts/timing and durable end state match the matrix, safe operations converge once, unsafe operations are not retried, and terminal poison/recovery evidence remains intact
**And** operator documentation, Admin support-safe parsing, full relevant regressions, and Release builds pass with no unexpected skips, warnings, or leaked processes.

### Story 7.9: Immutable Production Images

As a deployment operator,
I want production workloads to reference immutable image identities,
So that every deployed EventStore version can be traced to one approved build and rolled back without tag drift.

**Requirements coverage:** Primary FR34-C9 and NFR17-C4 for immutable image identity. Supports NFR11 release inventory and NFR16 provenance evidence.

**Architecture constraints:** AD-9, AD-11, AD-12, and AD-22. Production topology and image identity change together, the canonical validated OCI index digest—not a tag—is deployment authority, and every EventStore lineage edge derives from retained release evidence.

**UX coverage:** No primary UX-DR ownership. Topology may expose the approved repository, semantic version, shortened/full-copy immutable digest, source revision, and verification state as support-safe identifiers; it must not expose registry credentials, bearer tokens, workflow secrets, raw attestations, or call an unresolved tag “deployed.”

**Dependencies:** Stories 3.14 and 3.15 for a separately authorized conforming corrective release and independently validated exact-lineage `ReleaseIdentity`; Stories 5.6–5.9 for deploy-topology parity. Immutable rejected `v3.94.1` is permanently non-authorizing and cannot satisfy this dependency.

**Current reconciliation:** Story 7.9 remains backlog. Release tooling contains strong OCI index/digest provenance rules, but deployment documentation still teaches `latest`, `staging-latest`, and tag-only publish/push flows, while production overlays do not uniformly bind workloads to a validated digest. Advice to use a SemVer or Git-SHA tag is insufficient under current AD-11 because tags are resolvable names, not deployment authority.

**Acceptance Criteria:**

**Given** AppHost publish output and Docker/Kubernetes/other supported production profiles are inventoried
**When** the image matrix is validated
**Then** every workload and sidecar names its repository, owning release/source, platform requirements, provenance authority, allowed staging identity, and required production digest
**And** EventStore, any externally released Admin/UI image, domain/sample images included in a production profile, DAPR sidecars/services, OpenBao, data stores, brokers, and other container dependencies are included or explicitly externalized with an immutable platform-owned contract.

**Given** an EventStore production workload is rendered
**When** its image reference is inspected
**Then** it uses `repository@sha256:<64 lowercase hex>` for the exact validated OCI image-index digest recorded by the canonical `ReleaseIdentity`
**And** `latest`, `staging-latest`, SemVer-only, Git-SHA-tag-only, branch, channel, local-image, child-manifest-only, config-digest, or unresolved variable references fail production validation.

**Given** an EventStore image digest is proposed
**When** provenance validation runs
**Then** retained raw registry bytes prove the index digest, exact `linux/amd64` and `linux/arm64` child/config chain, source repository/revision/version labels, package/release manifest, workflow/Builds authority, and both immutable-child health smokes against one unmodified `ReleaseIdentity`
**And** missing evidence, mixed lineage, alternate codec, tag re-resolution, nonconforming index shape, failed/rejected release, or an observed digest outside the recorded chain blocks promotion.

**Given** `eventstore-admin-ui` or another EventStore-produced image is added to a production profile
**When** release ownership is checked
**Then** it has an explicit manifest inventory entry, AD-22 identity mapping, conforming multi-platform release evidence, and validated index digest before the profile may require it
**And** AppHost/container resource identity or a project `ContainerRepository` property alone cannot be treated as a released registry artifact.

**Given** third-party runtime images are rendered
**When** immutable-identity validation runs
**Then** each production reference resolves to an approved repository digest compatible with the required platform and pinned component/runtime contract, with a documented update owner and verification source
**And** version-looking mutable tags such as `1.18.0`, `7-alpine`, or provider channels are not accepted as immutable solely because they are more specific than `latest`.

**Given** a production image variable is missing, empty, malformed, tag-only, digest-mismatched, unmapped, or points to a non-approved registry/repository
**When** render or promotion validation executes
**Then** deployment fails before workload mutation with a support-safe diagnostic naming the affected resource and evidence category
**And** no default tag, locally cached image, previous successful value, registry response alone, or operator boolean silently fills the missing authority.

**Given** production workloads have been deployed
**When** runtime conformance is inspected
**Then** each observed pod/task/container image ID resolves to the exact approved digest or recorded platform child within its approved index chain and deployment evidence binds environment, workload, digest, release identity, time, and authorized deployment record
**And** requested manifest text, controller status, and actual runtime identity discrepancies are detected rather than flattened into a green deployment state.

**Given** rollback is required
**When** an operator selects a prior version
**Then** rollback references a previously validated immutable digest and retained compatible configuration/migration posture, creates a new attributable deployment record, and verifies runtime identity after rollout
**And** it never retags, deletes, overwrites, or re-resolves a historical release tag or claims rollback safety when schema/downgrade evidence is absent.

**Given** deployment and getting-started documentation is validated
**When** production commands, environment samples, Helm/Kubernetes/Docker/ACA examples, and troubleshooting steps are scanned
**Then** production examples use digest-bound identities and explain the `ReleaseIdentity` verification/promotion/rollback flow, while mutable tags are labeled staging/development-only
**And** no copy-pastable production path publishes, pushes, promotes, or deploys `latest`, `staging-latest`, an unvalidated SHA tag, or rejected `v3.94.1`.

**Given** Story 7.9 completion is requested
**When** structured publish-output/overlay scans, release-evidence verification, negative identity cases, representative platform renders, runtime image-ID readback, and rollback rehearsal run
**Then** every production workload uses and runs its approved immutable identity with exact lineage, every invalid case blocks before mutation, and evidence distinguishes prepared, externally authorized, deployed, and verified states
**And** no real registry publication or deployment is performed without its separately bound durable authority; validators, documentation tests, and affected Release builds pass with no unexpected skips or warnings.

### Story 7.10: Integration CI Recovery

As a quality maintainer,
I want every integration suite assigned to a runnable CI lane,
So that high-risk behavior is not left as an undocumented local-only promise.

**Requirements coverage:** Primary ownership of FR34-C10 for IntegrationTests on every push to `main` with persisted-state proof and NFR10's deterministic-versus-live lane separation; supporting NFR16 high-risk evidence visibility and NFR17 pinned infrastructure.

**Architecture constraints:** AD-9 and AD-12. Integration topology matches AppHost/deployment contracts, release-gate semantics remain distinct from live infrastructure signal, and high-risk outcomes retain inspectable artifacts rather than only a workflow conclusion.

**UX coverage:** No primary UX-DR ownership. Workflow/check summaries may expose suite, lane, product/infra/quarantine classification, duration, and artifact link only; they must not expose test secrets, bearer tokens, connection strings, raw payload fixtures, or support-unsafe logs.

**Dependencies:** Stories 5.6–5.9 for topology parity and Stories 7.6–7.8 for OpenBao, health, and resiliency infrastructure used by dedicated live lanes. Story 7.10 assigns runnable ownership; later Stories 7.11–7.13 strengthen evidence, classification, and advisory hygiene without reopening this lane contract.

**Current reconciliation:** Story 7.10 remains backlog. CI runs deterministic projects and a dedicated `Server.LiveSidecar.Tests` DAPR/Redis/PostgreSQL lane with OQ8 evidence, while advisory suites have a visible non-blocking workflow. The full `Hexalith.EventStore.IntegrationTests` Aspire project is still explicitly omitted, several test projects lack a single machine-checked lane owner, and workflow evidence does not yet provide a complete suite-to-lane inventory or consistent product-versus-infrastructure classification.

**Acceptance Criteria:**

**Given** every tracked test project, category/trait, external dependency, evidence validator, and workflow command is inventoried
**When** the CI ownership manifest is validated
**Then** each executable suite/subset has exactly one primary lane, owner, trigger, gate/advisory status, command, timeout, environment profile, dependency list, expected artifacts, and quarantine reference if applicable
**And** unowned, multiply owned, stale-path, non-executed, newly added, or permanently excluded projects fail inventory validation.

**Given** test dependencies are classified
**When** lanes are assigned
**Then** deterministic infra-free tests remain in the release-gate lane, live DAPR/state-store/broker/provider tests run in named dedicated lanes, full Aspire distributed-application tests run in a dedicated Aspire lane, and browser/advisory/performance work remains visibly separate
**And** a project name containing `Integration`, a fake DAPR client, or an in-memory substitute cannot by itself select a live lane or count as external-infrastructure proof.

**Given** the full `Hexalith.EventStore.IntegrationTests` project runs in CI
**When** its Aspire lane provisions the environment
**Then** pinned .NET, Aspire, DAPR CLI/runtime, Docker/provider images, root-declared dependencies, ports/endpoints, authentication inputs, AppHost profile, readiness waits, and test filters match the documented command and repository topology
**And** the lane does not rely on a developer machine, recursive/nested submodule initialization, unpinned latest tools, pre-existing containers, ambient credentials, or manual setup.

**Given** live-sidecar, OpenBao, broker, PostgreSQL/Redis, or full-Aspire setup starts
**When** setup, readiness, tests, or teardown fail
**Then** the workflow records a bounded phase-specific `infrastructure-blocked`, `product-failed`, `test-contract-failed`, `cancelled`, or `passed` classification and preserves the original failing command/exit status
**And** infrastructure failure never becomes a product pass/fail, product failure is not dismissed as flaky infrastructure, and an unrun platform remains unproven.

**Given** a lane executes on pull request, main push, scheduled/manual trigger, retry, or cancellation
**When** concurrency and timeout behavior is evaluated
**Then** triggers, path/branch rules, concurrency groups, maximum durations, cancellation handling, retry ownership, and release-gate consequences match the manifest
**And** cancellation cannot leave sidecars, containers, networks, temp credentials/files, ports, or evidence writers active on self-hosted or reusable runners.

**Given** test execution completes or fails
**When** result publication runs
**Then** TRX/CTRF, coverage where required, environment/version manifest, phase classification, skip/quarantine report, and approved high-risk evidence are uploaded under stable names with retention and `if: always()` behavior
**And** absence of required files fails publication, while artifact redaction scans reject tokens, connection strings, real tenant/payload data, provider credentials, and stack traces outside approved test diagnostics.

**Given** a suite cannot yet run reliably
**When** it is quarantined instead of silently omitted
**Then** a tracked entry names exact project/filter, owner, reason, dependency/blocker, created date, expiry/review date, expected lane, and removal condition and the workflow reports it visibly
**And** an inline comment, `continue-on-error`, broad filter, empty test discovery, or permanent `[Fact(Skip)]` without the tracked entry cannot satisfy ownership.

**Given** workflow supply-chain and permission posture is validated
**When** actions, reusable workflows, scripts, secrets, and checkout/submodule steps are inspected
**Then** external actions are SHA-pinned, permissions are least privilege, untrusted pull requests receive no protected secrets, root submodules are initialized only as required, and all commands use the repository's pinned solution/configuration/source-mode contract
**And** a branch-floating reusable workflow or action cannot be a release-gate authority without the separately approved repository policy.

**Given** Story 7.10 completion is requested
**When** ownership-manifest validation, workflow syntax/static checks, deterministic lane, live-sidecar lane, full-Aspire lane, provider-specific lanes, failure-classification fixtures, artifact/redaction checks, and cleanup assertions run
**Then** every integration suite is executed or explicitly dated/quarantined, the full Aspire project has recorded runnable evidence, and deterministic release gates remain separated from live infrastructure outcomes
**And** one retained green or correctly classified blocked/failed run per required lane records exact run/revision/tool identities with no hidden exclusions or leaked processes.

### Story 7.11: Persisted-State Evidence And Read-Back Helpers

As an integration-test author,
I want shared read-back helpers and mandatory persisted end-state evidence,
So that success cannot be inferred only from HTTP status, polling text, or mock calls.

**Requirements coverage:** Primary ownership of NFR16's shared persisted-evidence/readback slice; supports FR34-C10 with persisted readback and NFR7 with no-silent-loss verification.

**Architecture constraints:** AD-1, AD-3, AD-6, AD-7, AD-8, AD-12 and PRD §8.4. Helpers preserve stable identity and projection scope, distinguish freshness signals from durable truth, and expose evidence for assertions without replacing the production path or hiding provider assumptions.

**UX coverage:** No primary UX-DR ownership. These helpers verify the authoritative command/projection/recovery/audit evidence later consumed by Story 7.19; screenshots, rendered text, `202`, SignalR, and UI state alone are not persisted evidence.

**Dependencies:** Story 7.10 for runnable deterministic, live-sidecar, and Aspire lanes in which the helpers and migrated scenarios execute.

**Current reconciliation:** Story 7.11 remains backlog. `Hexalith.EventStore.Testing.Integration` provides topology fixtures, DAPR prerequisites, and benchmark helpers, while individual integration tests perform ad hoc Redis/DAPR reads. No shared typed read-back surface or closed scenario-to-evidence matrix currently requires consistent detail/index/marker/lifecycle/checkpoint/publication/audit assertions across high-risk tests.

**Acceptance Criteria:**

**Given** high-risk command, query/projection, delivery, erasure, read-model batch, idempotency, rebuild, publication recovery, poison recovery, Admin audit, secret readiness, and deployment scenarios are inventoried
**When** the evidence matrix is validated
**Then** each scenario names exact authoritative persisted records, expected identities/versions/states, absence proofs, provider/profile, ordering/atomicity boundary, timeout, and owning test/lane
**And** every row enumerates required event, metadata, status/archive, detail, index, batch marker/receipt, lifecycle, checkpoint, retry/recovery, CloudEvent, audit, or runtime evidence explicitly—never “where applicable.”

**Given** multiple suites need platform-state inspection
**When** helpers are added to `Hexalith.EventStore.Testing.Integration`
**Then** typed asynchronous seams can read EventStore event/metadata/status, projection detail/index/batch/lifecycle/checkpoint, publication/dead-letter, Admin audit, DAPR component, and CloudEvent evidence through supported Dapr APIs and owning-actor boundaries on the Platform-supplied environment; reusable module helpers require no provider SDK, TCP database endpoint, private actor-key layout or backend credential
**And** each call requires explicit tenant/domain/aggregate/projection/operation identity as applicable and returns value, presence, version/schema, ETag only as private concurrency evidence, provider/profile, and observation time without silently constructing broad or cross-tenant keys.

**Given** provider-portable behavior is under test
**When** state is read back
**Then** acceptance exercises application operations through Dapr and verifies logical persisted values via the appropriate Dapr state/actor boundary
**And** direct backend tooling is permitted only for explicitly identified isolated setup, deliberate fault injection or physical diagnostics outside shipped runtime paths; it cannot substitute for Dapr-path correctness evidence or make private actor storage an application contract. Story 6.6 retains its stricter prohibition on direct-database product evidence.

**Given** eventual consistency or asynchronous recovery must settle
**When** a helper waits for evidence
**Then** it uses a bounded cancellable polling contract with explicit target predicate, timeout, interval/backoff, maximum observations, accepted transient states, and captured last observation
**And** it uses no unbounded loop or arbitrary fixed sleep, does not swallow provider/cancellation failures, and cannot turn timeout/unknown into empty/default success.

**Given** a test asserts a successful mutation or delivery
**When** read-back completes
**Then** the test—not the helper—asserts exact persisted business output plus every required marker, lifecycle, checkpoint, receipt, publication, and audit relationship from the matrix
**And** an HTTP response, mock invocation, log line, generated operation id, UI toast, notification, or one state row cannot substitute for coordinated end-state proof.

**Given** a denied, conflicting, expired, corrupt, unreadable, cancelled, unavailable, or unsafe legacy path is tested
**When** negative evidence is captured
**Then** the helper supports bounded absence/non-advancement assertions for events, state, handlers, batches, markers, checkpoints, audit intent, and downstream work together with the expected durable failure/reconciliation record
**And** “not found” is accepted only after tenant-safe authoritative inspection and cannot be inferred from denial, timeout, malformed response, or an unavailable provider.

**Given** concurrent or crash-recovery behavior is tested
**When** before/after evidence is collected
**Then** stable operation/message/fence identities correlate all observations, captured versions prove monotonic transitions, and final state can be compared with the single-writer canonical baseline
**And** helpers do not reuse state between tests, hide race windows, normalize conflicting states, or overwrite the evidence that demonstrates the failure.

**Given** read-back diagnostics or artifacts are emitted
**When** values are formatted
**Then** output is bounded to safe identifiers, schemas, counts, state names, versions, timestamps, and hashes explicitly permitted by the evidence profile
**And** event/read-model payloads, protected bytes, raw state keys, tokens, secret values, decoded claims, connection strings, cursors, ETags, and provider exception bodies are redacted or retained only in access-controlled test-internal memory.

**Given** existing integration scenarios migrate
**When** helper adoption and compatibility are reviewed
**Then** duplicated ad hoc polling/key decoding is removed where the shared contract applies, intentional backend setup/fault/physical-diagnostic reads remain purpose-documented and isolated from application correctness evidence, and public testing-package changes are additive and warnings-as-errors clean
**And** migration does not weaken assertions, replace production stores with fakes, or make tests pass by broadening timeouts or accepting more terminal states.

**Given** Story 7.11 completion is requested
**When** helper unit/contract tests, tenant/provider/timeout/cancellation/redaction negative tests, and every matrix scenario run in its Story 7.10 lane
**Then** persisted end-state or non-mutation evidence—not transport/mocks alone—proves each outcome and exact cross-record invariants hold through production paths
**And** the Testing.Integration package, migrated suites, Release build, and live/Aspire lanes pass with no unexpected skips, warnings, evidence leakage, or hidden eventual-consistency waits.

**Given** a validated Platform descriptor binds the run, synthetic tenant/data isolation, gateway, an enrolled synthetic domain operation and the owning actor/Dapr read path with the required private credentials
**When** the Platform integration test submits one stable command through the authenticated EventStore gateway and observes its original outcome within a bounded cancellable wait
**Then** fresh logical owning-actor readback proves the exact expected event identity, payload, sequence and available authoritative stream metadata, with the command's required durable status/publication relationships explicitly enumerated by the scenario
**And** `/ready`, HTTP 202, raw Redis string writes/reads, a physical-store snapshot or a helper-created result cannot pass persistence acceptance; missing bindings/domain enrollment, denial, timeout or unavailable readback fail the lane without startup, fake data, broadened grants, unexpected skip or blind command resubmission.

**Given** logical readback uses an explicitly declared resource/module/endpoint tuple in the existing validated descriptor and its runner-owned private credential channel
**When** the shared helper is called with a foreign tenant, missing/wrong owner or endpoint, disposed descriptor, cancellation, malformed/incomplete response or an unsupported authoritative field
**Then** it rejects the call before disclosing cross-tenant state or reports the exact bounded failure; it constructs no physical actor key, scans no database and creates/stops no infrastructure
**And** it never turns denial, timeout, unavailable metadata or missing credentials into an empty successful stream, NotFound or fabricated LastModified/ETag/retention metadata; fresh reads and finite count/byte/time limits remain explicit.

**Given** `TestEnvironmentStreamReader.ReadStoredStreamAsync` is a public testing-package method returning `AggregateMetadata` and event envelopes
**When** its Redis implementation is replaced by a logical Dapr reader
**Then** Story 3.18 inventories source/binary/wire and behavioral compatibility, identifies actual consumers and approves the additive/deprecation/removal or SemVer-major migration before any incompatible change; a narrower actor response cannot be populated with invented legacy fields
**And** shared-helper conformance and release remain blocked while the direct-provider read path is still reachable; this correction grants no temporary provider exception, automatic API removal, silent endpoint reinterpretation or new dependency/version choice.

### Story 7.12: Fake And Integration Test Reclassification

As a quality maintainer,
I want test labels to reflect actual external dependencies and proof boundaries,
So that fake-only evidence cannot be mistaken for integration or production-path proof.

**Requirements coverage:** Primary ownership of NFR10's test-tier/classification accuracy slice; supporting FR34 CI recovery and NFR16 evidence integrity.

**Architecture constraints:** AD-9 and AD-12. A claimed topology/provider boundary must actually run, and test classification is derived from observed process/service/store boundaries rather than project names or aspirational comments.

**UX coverage:** No primary UX-DR ownership. This story affects quality evidence only; fake component/page tests may prove rendering contracts but never authoritative persisted UX evidence or real browser/host behavior.

**Dependencies:** Stories 7.10 and 7.11 for the canonical lane inventory and shared production-path read-back seams used by retained live tests.

**Current reconciliation:** Story 7.12 remains backlog. `Hexalith.EventStore.Testing.Integration.Tests` mostly tests fixtures/builders with recording substitutes and already runs in the deterministic CI list, while `Hexalith.EventStore.IntegrationTests` mixes in-memory/WebApplicationFactory tests with full Aspire, Redis, Keycloak, DAPR, and spawned-process proofs. Names, locations, and comments do not consistently communicate the boundary each test actually exercises.

**Acceptance Criteria:**

**Given** every test project, class, collection, category/trait, fixture, process, network endpoint, state store, broker, provider, and substitute is inventoried
**When** classification runs
**Then** each test declares one primary tier—unit, component/contract, host-pipeline, live-sidecar, full-Aspire, provider-conformance, browser E2E, advisory, or performance—and the exact boundary/evidence it proves
**And** classification is machine-checkable against project references, fixtures, traits, and Story 7.10 lane ownership rather than inferred only from folder/project names.

**Given** a test uses only mocks, substitutes, recording handlers, in-memory stores, synthetic clocks, or direct class calls
**When** it is reviewed
**Then** it moves to or is explicitly classified as deterministic unit/component/contract scope and its description states what it does not prove
**And** `Integration`, `E2E`, `Live`, provider names, or production-evidence claims are removed unless the corresponding external boundary actually runs.

**Given** a test claims host-pipeline integration
**When** its fixture executes
**Then** the real configured ASP.NET middleware/routing/auth/serialization pipeline runs in process, while each substituted external dependency is named and excluded from the claim
**And** a test-auth handler or in-memory state store does not invalidate the host-pipeline claim but cannot become OIDC, DAPR, provider, durability, restart, or cross-host proof.

**Given** a test remains in live-sidecar, full-Aspire, provider-conformance, or browser E2E scope
**When** its evidence is inspected
**Then** it starts/connects to the named real DAPR sidecar, AppHost resource graph, state store, broker, OpenBao/provider, browser, or process boundary and asserts the required production-path evidence from Story 7.11
**And** a fake client, mocked HTTP call, parsed YAML, generated manifest, or in-memory adapter alone cannot satisfy that tier.

**Given** one class contains cases from different tiers
**When** reclassification is applied
**Then** tests are split into the appropriate projects/collections or carry exact non-overlapping traits and fixtures that route them to one primary lane each
**And** no broad filter causes live tests to run accidentally in deterministic CI, fake tests to inflate live coverage, or one test to execute twice under conflicting gate semantics.

**Given** files/projects are moved or renamed
**When** repository and workflow updates run
**Then** namespaces, assembly attributes, project references, solution membership, coverage settings, test filters, result paths, documentation, and ownership manifest remain consistent
**And** tests, fixtures, assertions, or failure history are not silently deleted, disabled, duplicated, or weakened during mechanical relocation.

**Given** a test has an unavailable external prerequisite
**When** discovery/execution occurs
**Then** the owning live lane reports the Story 7.10 infrastructure/quarantine classification with exact prerequisite and expiry rather than allowing a runtime self-skip to masquerade as a passing test
**And** deterministic tests remain runnable without Docker/DAPR/provider/browser prerequisites and never probe developer-local ambient services.

**Given** classification drift is introduced
**When** CI inventory validation scans new/changed tests
**Then** missing tier/lane ownership, forbidden live dependency in deterministic scope, substitute-only live claim, untracked skip, stale path, and empty discovered test set fail with an actionable project/test identifier
**And** exception rules are explicit, owner-bound, dated, and do not relax NFR16 evidence requirements.

**Given** Story 7.12 completion is requested
**When** the full test inventory, classification validator, deterministic lane, host-pipeline suites, every live/provider/browser lane, and representative fake-versus-real negative fixtures run
**Then** each test executes exactly once in the correct lane, reported tier and actual dependencies agree, and all production-path claims cite real persisted/topology/browser evidence
**And** solution/Release builds and test discovery pass with no orphaned projects, hidden tests, unexpected skips, or fake-only integration claims.

### Story 7.13: Advisory And Performance Workflow Hygiene

As a quality maintainer,
I want advisory and performance work to remain runnable, visible, and owner-bound,
So that non-release-blocking evidence cannot quietly decay into permanent green-looking skips.

**Requirements coverage:** Primary ownership of NFR10's advisory/performance accountability slice; supporting FR34 operational-test recovery and NFR16 evidence integrity.

**Architecture constraints:** AD-9 and AD-12. Advisory signal remains explicitly distinct from release authority, workflow outcomes preserve exact suite status, and quantitative performance claims require a declared workload, environment, samples, and approved baseline rather than an invented threshold.

**UX coverage:** No primary UX-DR ownership. Browser and future UI-performance jobs may support later Admin conformance, but this story neither defines Admin interactions nor creates a numerical UX release budget without measured production evidence.

**Dependencies:** Stories 7.10–7.12 for canonical lane ownership, persisted evidence, and honest test-tier classification.

**Current reconciliation:** Story 7.13 remains backlog. `.github/workflows/advisory-tests.yml` runs on pull requests, main pushes, and manual dispatch with pinned browser setup, bounded timeout, result upload, and an explicitly non-release-blocking purpose. Its three projects execute inside one globally `continue-on-error` job, many governance/evidence/browser tests are intentionally skipped red-phase scaffolds, and there is no closed green-or-quarantine ledger or dedicated performance workflow. Benchmark dataset helpers and opt-in DAPR performance prerequisites exist, while the planning authority explicitly defers quantitative UI budgets until a measured production baseline exists.

**Acceptance Criteria:**

**Given** advisory, browser, governance, operational-evidence, benchmark, load, and performance projects, filters, traits, scripts, and workflow jobs are inventoried
**When** the advisory/performance ownership manifest is validated
**Then** every executable scope has one owner, purpose, tier, trigger, command, timeout, tool/browser/infrastructure prerequisites, expected artifacts, gate/advisory semantics, and either a retained green-evidence requirement or tracked quarantine reference
**And** an unowned project, stale path, duplicate lane, empty discovery set, undocumented opt-in environment variable, or job that exists only in comments fails validation.

**Given** an advisory or performance workflow is invoked
**When** its environment is prepared
**Then** it has a documented runnable manual trigger plus appropriate pull-request, main, or scheduled coverage; bounded concurrency and timeout; pinned .NET/browser/action/tool identities; and explicit dependency readiness
**And** it does not depend on ambient developer services, mutable latest tools, protected secrets on untrusted changes, nested submodule initialization, or an undocumented local command.

**Given** multiple advisory suites execute in one workflow
**When** one passes, fails, skips, times out, is cancelled, or is infrastructure-blocked
**Then** each suite's exact command, discovery count, executed/passed/failed/skipped totals, duration, exit status, and classification are retained independently and the workflow summary exposes the aggregate without losing the original failure
**And** job-level `continue-on-error`, shell aggregation, a green check icon, or successful artifact upload cannot relabel a failed, empty, skipped, or unrun suite as passed.

**Given** a test, suite, job, or performance claim is not currently green and runnable
**When** it remains advisory or is quarantined
**Then** a tracked entry records exact scope, owner, reason, created date, review/expiry date, prerequisite or defect, expected evidence, target lane, and objective removal condition
**And** permanent `[Fact(Skip)]`, a broad exclusion filter, issue-free prose, expired quarantine, or global `continue-on-error` cannot satisfy that accountability contract.

**Given** skip and discovery governance runs
**When** source, TRX, and the ownership manifest are compared
**Then** every intentional skip maps to one unexpired quarantine entry, every expected test is discovered in its declared lane, and resolved scaffolds have their skip/quarantine removed in the same change
**And** a suite containing only skipped tests, zero executed cases, or newly added untracked skips reports a non-passing advisory outcome even when the test runner exits successfully.

**Given** a benchmark, load, latency, throughput, or UI-performance job is introduced or retained
**When** it publishes a result
**Then** evidence records revision, workload/dataset and seed, topology/provider, resource shape, tool versions, warm-up, sample/window rules, retry/error treatment, raw measurements, clock method, and statistical calculation sufficient to reproduce the stated claim
**And** it reports path viability or sample-only evidence when those are all that ran; it cannot claim an NFR, regression, or release threshold from a synthetic default, a developer machine, under-powered samples, omitted errors, or an unapproved baseline.

**Given** no measured production baseline supports a quantitative UI-performance budget
**When** advisory policy and Admin browser checks are evaluated
**Then** the absence remains an explicit dated follow-up with an owner and baseline-establishment condition, while qualitative loading, responsiveness, accessibility, and support-safety contracts remain enforceable
**And** no arbitrary millisecond, bundle-size, Lighthouse, or throughput number becomes a release gate or acceptance threshold merely to close this story.

**Given** advisory status is intentionally non-release-blocking
**When** workflow checks and release dependencies are inspected
**Then** names, summaries, documentation, and branch/release wiring consistently label that status and surface failures to maintainers without blocking the release gate
**And** promoting any advisory result to release authority requires an explicit policy change, stable green evidence, approved ownership, and corresponding release-workflow validation rather than an incidental job-name or dependency edit.

**Given** a workflow finishes under any outcome
**When** evidence publication and cleanup execute
**Then** stable per-suite results, coverage where required, summaries, environment manifests, raw performance samples where applicable, and quarantine status upload with `if: always()` behavior and bounded retention, while temporary processes and infrastructure are stopped
**And** required-artifact absence, secret/token/connection-string leakage, unsafe payload capture, orphaned services, or inaccessible evidence is reported as an explicit evidence or infrastructure failure.

**Given** an advisory project or workflow is removed, merged, renamed, or replaced
**When** the ownership manifest changes
**Then** the same change records its successor or justified retirement, migrates or disposes every test/quarantine/evidence obligation, and updates solution, workflow, documentation, and artifact references
**And** removal cannot be used to make unresolved red-phase, accessibility, governance, evidence, or performance work disappear from status reporting.

**Given** Story 7.13 completion is requested
**When** manifest validation, workflow static checks, manual-trigger rehearsal, per-suite pass/fail/skip/empty/cancelled fixtures, quarantine-expiry checks, artifact/redaction validation, and one representative benchmark or explicit no-performance-job disposition run
**Then** every advisory/performance scope is runnable or transparently quarantined, exact outcomes remain visible despite non-blocking semantics, and any quantitative claim is reproducible and baseline-authorized
**And** retained run evidence identifies the exact revision and toolchain with no hidden exclusions, invented UI budget, leaked data, or advisory result masquerading as a release gate.

#### Audit acceptance additions (2026-11-20)

- Reconcile the advisory project list with actual project files and identify the successor or retirement of `Hexalith.EventStore.DeferredWorkGovernance.Tests`. Exercise a passing suite, a failing suite and a missing project. Require an accurate job conclusion and per-suite summary in each case while release continues to depend on its designated CI workflow.
- Exercise the same docs lint, pinned compatible link checker and version checks locally and in the delivered CI configuration. Verify that the badge points to a real check and a broken local target is reported. Track the observed registration-cost timeout with repeated isolated and concurrent runs before assigning a performance budget.
- With Hexalith.CiCd, inventory shared workflow refs against FR25 and Story 3.8. Record the resolved revision for governed moving refs and verify the release caller's lock. Assess pinning plus automated updates where policy allows. Refer any change to mandated `@main` security callers to the policy owner and verify the rendered callers after upstream delivery.

### Story 7.14: Admin Shell And Canonical Route Migration

As an EventStore operator,
I want the existing Admin UI to become one canonical dashboard shell,
So that operational navigation and legacy deep links remain coherent without creating another host.

**Requirements coverage:** Primary NFR14 and UX-DR1–UX-DR5 plus UX-DR23. Owns the canonical shell, route inventory and navigation evidence for FR34-C11. Supports FR13’s typed-client UI boundary.

**Architecture constraints:** AD-11 and AD-21. `Admin.UI` remains the single UI host, FrontComposer dependencies use one catalog-governed family version in both source and package modes, and the UI remains a typed-client consumer with no per-message MVC command/query controllers.

**UX coverage:** Primary ownership of the in-place host, single FrontComposer module entry, ten-tab information architecture, legacy-route migration, FrontComposer/Fluent composition, and optional command-palette boundary in UX-DR1–UX-DR5 and UX-DR23. Story 7.19 owns operational content/evidence interactions, while Story 7.20 owns theme, accessibility, localization, and responsive conformance.

**Dependencies:** Stories 7.4 and 7.5 for honest deferred surfaces and the shared typed Admin client consumed by the consolidated host.

**Current reconciliation:** Story 7.14 remains backlog. `src/Hexalith.EventStore.Admin.UI` already owns resource/container identity `eventstore-admin-ui`, Fluent UI V5 pages, an optional command palette, and 22 route templates, but exposes feature-by-feature left navigation rather than one ten-tab dashboard and references neither FrontComposer Shell nor Contracts.UI. The imported Builds catalog currently sets `HexalithFrontComposerVersion` to `4.1.1`, pins Shell but has no `Hexalith.FrontComposer.Contracts.UI` entry; that dated value is evidence, not a locally frozen version.

**Acceptance Criteria:**

**Given** project, solution, deployment, AppHost, DAPR, container, and route ownership are inspected
**When** the shell migration is applied
**Then** `src/Hexalith.EventStore.Admin.UI` evolves in place and retains its assembly, service, resource, DAPR, and container identity `eventstore-admin-ui`
**And** no second EventStore UI executable, host resource, container, module registration, router, or duplicate feature-page implementation is created.

**Given** the UI composes the host shell
**When** Debug/source and Release/package dependency graphs restore and build
**Then** `Hexalith.FrontComposer.Shell` and `Hexalith.FrontComposer.Contracts.UI` resolve as one compatible family from the Builds catalog's single `HexalithFrontComposerVersion`, with Contracts.UI first added to that catalog under the same variable when absent, and Fluent UI Blazor V5 remains the component system
**And** no consuming project supplies a local FrontComposer version, mixed family version, direct DLL path, branch-floating package, hidden transitive substitute, or source/package boundary mismatch.

**Given** FrontComposer discovers EventStore navigation
**When** the host/module registry is evaluated
**Then** exactly one module with stable id `event-store-admin` and label **Event Store Admin** opens the existing Admin UI dashboard and remains selected for every child tab and detail route
**And** Commands, Streams, DAPR, Storage, Tenants, or any other EventStore feature does not register a competing host-level module entry.

**Given** the canonical information architecture is rendered
**When** an authorized operator opens the module
**Then** one URL-addressable, keyboard-operable `FluentTabs` set owns exactly Overview, Commands, Streams & Events, Projections, Tenants & Access, Topology, Storage & Snapshots, Recovery, Deferred & Backlog, and Settings in the approved order
**And** selecting, reloading, bookmarking, using browser back/forward, or opening a permitted deep link preserves the active tab and relevant bounded route/query state without creating a nested second navigation system.

**Given** route migration begins
**When** the machine-validated route manifest is inspected
**Then** it assigns exactly one canonical tab/detail target and parameter/query/fragment policy to `/`, `/commands`, `/streams`, `/streams/{tenant}/{domain}/{aggregate}`, `/events`, `/types`, `/projections`, `/tenants`, `/dapr`, `/dapr/actors`, `/dapr/pubsub`, `/dapr/resiliency`, `/dapr/health-history`, `/services`, `/storage`, `/snapshots`, `/health`, `/health/dead-letters`, `/consistency`, `/backups`, `/compaction`, and `/settings`
**And** every existing route is either the one canonical implementation or an explicit compatibility redirect; `/backups` resolves to Deferred & Backlog or the exact unsupported state established by Story 7.4.

`/types` belongs to Streams & Events / Type Catalog. The manifest preserves `tab=events`, `tab=commands`, and `tab=aggregates`; omission selects the catalog default, and an unknown tab falls back to that default with a bounded notice. Reload, bookmarks, browser history and any compatibility redirect preserve authorized safe state and resolve to one canonical implementation. The route and every permitted/default/unknown-tab case are included in completion tests.

**Given** a canonical or compatibility URL is requested
**When** routing resolves it
**Then** the owning dashboard tab or detail surface renders under the selected `event-store-admin` module, authorized tenant/domain/aggregate and safe filters are preserved according to the manifest, and browser history reaches the canonical URL without a redirect loop
**And** malformed, unknown, denied, or cross-tenant parameters fail closed without disclosing resource existence, raw values, or a stale legacy page; the sole declared unknown-selector fallback is `/types` with an unknown `tab`, which follows the catalog-default behavior above and grants no tenant or authorization exception.

**Given** legacy page components contain reusable feature content
**When** they are migrated behind the dashboard
**Then** shared content is extracted or hosted once under its owning canonical route and legacy entry points delegate or redirect to that owner
**And** the migration does not fork API clients, authorization, polling/SignalR state, mutation behavior, page models, or tests between old and new implementations.

**Given** the dashboard uses the shared Admin transport
**When** shell, tab, detail, or utility code requests data or submits an operation
**Then** it consumes Story 7.5's typed client facets through one composition root and preserves gateway/Admin policy boundaries
**And** the Razor host contains no generated or hand-written per-message MVC controller, direct handler/actor/state-store call, raw DAPR invocation, locally reconstructed endpoint, or duplicate ProblemDetails parser.

**Given** the optional command palette is retained
**When** it opens, searches, and activates a result
**Then** it uses Fluent dialog/input/list primitives, supplements visible tabs and controls, filters entries by current tenant and role, keeps the module/tab selection coherent, and returns focus safely
**And** it does not reveal inaccessible resource names, bypass authorization, replace primary navigation, or expose a runnable entry for any Story 7.4 deferred operation; if omitted, no dormant shortcut or undocumented key binding remains.

**Given** shell loading or routing fails
**When** an operator encounters unavailable FrontComposer composition, an unknown route, denied scope, or a failed tab load
**Then** the single host renders an accessible support-safe state with bounded recovery/navigation choices and retains no false selected feature or stale authorization state
**And** exception bodies, claims, tokens, tenant inventories, raw route values, internal endpoints, and component stack traces are not disclosed.

**Given** Story 7.14 completion is requested
**When** Admin.UI host/component/route tests, every manifest route and redirect case, browser history/deep-link checks, tenant/role and command-palette negatives, AppHost resource/container tests, FrontComposer Debug/source and Release/package-mode checks, and duplicate-host/page/controller scans run
**Then** one `eventstore-admin-ui` host exposes one selected `event-store-admin` module and all approved routes resolve to exactly one ten-tab dashboard implementation
**And** solution restore/build and focused browser tests pass with the catalog-authoritative FrontComposer family, Fluent UI V5, no broken legacy links, duplicate pages, unexpected skips, or warnings.

### Story 7.15: GDPR Aggregate Erasure Backlog

As a product owner,
I want GDPR aggregate erasure and tombstoning tracked independently,
So that legal retention, crypto-shred, replay, backup, and audit questions are not hidden in projection cleanup.

**Requirements coverage:** Primary ownership of FR35's GDPR aggregate-erasure planning slice.

**Architecture constraints:** AD-5 and AD-13. This is a specification/backlog artifact only: EventStore append-only history, projection cleanup, crypto-shredding, and legal erasure remain distinct boundaries, and no runtime mutation is authorized by completing this story.

**UX coverage:** No primary UX-DR ownership. Story 7.4 owns the disabled/unsupported Admin presentation; this artifact may define future operator evidence and denial needs but creates no runnable GDPR control.

**Dependencies:** Story 1.14's generic projection/read-model erasure boundary and Story 7.6's future secret/key-management posture are inputs, not proof that aggregate erasure is implemented. Legal/product retention authority is an explicit unresolved dependency.

**Current reconciliation:** The planned output `_bmad-output/planning-artifacts/backlog/gdpr-1-aggregate-erasure.md` exists and the sprint ledger marks Story 7.15 done as planning work, but its front matter still says `status: draft`. It already separates aggregate erasure from Story 1.14 and lists broad scope, non-goals, dependencies, risks, and validation expectations; completion must reconcile artifact status and add enough decision/evidence structure for a future implementation story without changing runtime behavior.

**Acceptance Criteria:**

**Given** the GDPR-1 artifact is reviewed
**When** scope completeness is validated
**Then** it separately inventories write-model streams/events, metadata, snapshots, projection detail/index/checkpoints, brokered events and dead letters, backups/restores, caches/search exports, logs/telemetry, audit records, encryption keys, and replicas or derived copies
**And** each category states whether the future question is erase, tombstone, redact, retain, crypto-shred, rebuild, or explicitly unresolved rather than using one generic deletion promise.

**Given** legal and product authority is not encoded in this repository
**When** retention, legal hold, data-subject verification, jurisdiction, audit retention, backup expiry, and proof-of-erasure decisions are recorded
**Then** the artifact names the required decision owner, question, prerequisite, evidence, and approval gate for each unresolved policy
**And** it does not invent a retention period, claim legal compliance, or allow repository-story approval to substitute for legal/product authorization.

**Given** EventStore history is append-only
**When** future tombstone and crypto-shred alternatives are compared
**Then** the artifact defines aggregate identity/scope, tenant isolation, key hierarchy and blast radius, replay/query behavior, snapshot/read-model regeneration, duplicate/idempotent request behavior, failure recovery, and what remains observable after each alternative
**And** it forbids rewriting event history, cross-tenant discovery, or treating deletion of a projection row, encryption key, current snapshot, or broker message as complete aggregate erasure.

**Given** backups, downstream publications, and audit evidence may outlive online state
**When** lifecycle and verification requirements are specified
**Then** the artifact identifies restore-time re-erasure/tombstone rules, retention/expiry interactions, downstream owner boundaries, immutable audit minimization, reconciliation states, and evidence sufficient to prove completed, partial, blocked, failed, or not-applicable disposition
**And** a successful API response, UI message, primary-store absence, or key-deletion request alone cannot prove end-to-end erasure.

**Given** a future implementation is proposed
**When** its readiness gate is evaluated
**Then** it requires an approved dedicated specification and story set covering identity/authorization, legal policy, state matrix, concurrency/idempotency, crash recovery, provider portability, migration/rollback, security/privacy threat analysis, and persisted high-tier tests
**And** this backlog artifact, Story 1.14 completion, Story 7.15 completion, or an Admin placeholder grants no authority to implement or expose runtime erasure.

**Given** Story 7.15 planning completion is asserted
**When** `_bmad-output/planning-artifacts/backlog/gdpr-1-aggregate-erasure.md`, its metadata, source-story link, and sprint ledger are checked independently
**Then** scope, non-goals, dependencies, risks, decision owners/gates, validation expectations, and the explicit no-runtime-authority statement are present and internally consistent, with `source_story: 7.15`
**And** artifact and ledger statuses no longer contradict one another, all referenced paths/requirements resolve, and no code, UI action, data deletion, secret rotation, deployment, or external approval is performed by this planning story.

### Story 7.16: Admin Interactive OIDC Backlog

As a product owner,
I want Admin interactive OIDC login tracked independently,
So that authorization-code/PKCE, forwarded user identity, claim normalization, and session UX remain separate from immediate auth guards.

**Requirements coverage:** Primary ownership of FR35's Admin interactive OIDC planning slice.

**Architecture constraints:** AD-3, AD-10, and AD-13. This story defines a future identity boundary only; current application-layer authentication, tenant authorization, shared claims normalization, and attributable audit remain mandatory, and no login runtime or identity-provider change is authorized.

**UX coverage:** No primary UX-DR ownership. UX-DR22's unavailable-operation treatment remains owned by Story 7.4. This artifact records future login, denial, expiry, and reauthentication UX requirements without enabling a sign-in button or presenting OIDC as available.

**Dependencies:** Stories 5.3, 7.2, and 7.3 for current production auth guards, shared claims normalization, and attributable Admin mutation audit. Identity-provider ownership, client registration, callback/origin policy, and session requirements remain separately approved external dependencies.

**Current reconciliation:** The planned output `_bmad-output/planning-artifacts/backlog/iam-1-admin-oidc-login.md` exists and the sprint ledger marks Story 7.16 done as planning work, but its front matter remains `status: draft`. It already names authorization-code with PKCE, user-token forwarding, gateway-aligned claims, key risks, and validation themes; completion must reconcile status and turn those themes into a decision-ready future boundary without implementing login.

**Acceptance Criteria:**

**Given** the IAM-1 artifact is reviewed
**When** future authentication flow scope is validated
**Then** it defines authorization-code with PKCE initiation, state/nonce and correlation protection, approved redirect and post-logout URIs, callback validation, code exchange, issuer/audience/signature/time validation, logout, session expiry, reauthentication, cancellation, and provider-unavailable outcomes
**And** it explicitly forbids ROPC, implicit flow, self-minted end-user tokens, tokens in URLs/logs/browser storage not approved by the threat model, and service identity masquerading as a human operator.

**Given** Admin.UI calls Admin.Server through the platform boundary
**When** identity propagation is specified
**Then** the artifact distinguishes browser session, attributable end-user access token, Admin.UI service identity, DAPR API token, and downstream service identity; defines which component may hold/forward each credential; and preserves the authenticated user/tenant/permission context required by Stories 7.2 and 7.3
**And** no forwarded caller header, UI role flag, service credential, or infrastructure scope can synthesize or broaden user authority.

**Given** claims differ across identity providers
**When** normalization and authorization are designed
**Then** the artifact consumes Story 7.2's canonical subject, tenant, permission, and role contract, defines missing/malformed/duplicate/conflicting claim handling, and requires current authorization on every protected route and mutation disposition
**And** login success alone grants no tenant, Admin role, resource visibility, or mutation permission.

**Given** an unauthenticated, expired, revoked, denied, wrong-tenant, consent-failed, callback-error, or provider-unavailable state occurs
**When** future Admin UX behavior is specified
**Then** the artifact defines accessible support-safe messaging, focus destination, bounded retry/reauthentication, preservation or clearing of safe route intent, session data disposal, and non-disclosing denial behavior
**And** it does not reveal tenant/resource existence, claim contents, tokens, authorization URLs containing sensitive data, provider exception bodies, or whether another identity would have access.

**Given** a state-mutating operation crosses authentication or token refresh boundaries
**When** audit and replay behavior is specified
**Then** the future design binds subject/session/tenant/permission, operation identity, token authentication time where policy requires it, intent, terminal disposition, and correlation without persisting raw tokens or unnecessary claims
**And** silent token renewal, browser retry, callback replay, or service restart cannot duplicate a mutation or detach it from the attributable user.

**Given** a future implementation story is proposed
**When** its readiness is assessed
**Then** it requires approved identity-provider/client-registration authority, threat model, credential/cookie storage policy, CSRF/XSS/open-redirect controls, key rotation and clock-skew rules, deployment secret contract, logout/revocation limitations, accessibility/localization design, migration/rollback, and host/browser/integration test plan
**And** this artifact, Story 7.16 completion, a development token provider, or current bearer authentication does not authorize production interactive OIDC.

**Given** Story 7.16 planning completion is asserted
**When** `_bmad-output/planning-artifacts/backlog/iam-1-admin-oidc-login.md`, its metadata, source-story link, and sprint ledger are independently validated
**Then** scope, non-goals, dependencies, risks, identity/credential boundaries, decision owners/gates, UX states, validation expectations, and explicit no-runtime-authority statement are present and internally consistent, with `source_story: 7.16`
**And** artifact and ledger statuses no longer contradict one another, referenced requirements resolve, and no client registration, provider configuration, secret, callback, cookie, login UI, or deployed authentication behavior is created or changed.

### Story 7.17: Aggregate Test-Kit Backlog

As a product owner,
I want the aggregate test kit tracked independently,
So that fixture ergonomics, replay determinism, idempotency, rejection, and package dependencies receive focused design.

**Requirements coverage:** Primary ownership of FR35's aggregate test-kit planning slice.

**Architecture constraints:** AD-2, AD-6, AD-12, and AD-13. A future kit must remain domain-centric and lightweight, preserve EventStore identity/serialization semantics, and state honestly which deterministic behavior it proves versus which production path requires higher-tier evidence.

**UX coverage:** No direct UX requirement applies. This is developer testing ergonomics only and creates no Admin surface or operator workflow.

**Dependencies:** Stable domain-service SDK and aggregate-discovery contracts, testing-package split/compatibility decisions, and separate event-versioning/upcasting specifications if mixed historical versions enter fixture scope.

**Current reconciliation:** The planned output `_bmad-output/planning-artifacts/backlog/kit-1-aggregate-test-kit.md` exists and the sprint ledger marks Story 7.17 done as planning work, but its front matter remains `status: draft`. It already identifies `Given(events).When(command).Then(events)`, replay/idempotency/rejection/metadata goals, lightweight package boundaries, risks, and validation themes; completion must reconcile status and define a future consumable contract without adding the package or runtime helpers.

**Acceptance Criteria:**

**Given** the KIT-1 artifact is reviewed
**When** the future public fixture contract is specified
**Then** it defines typed setup, command execution, expected emitted events, rejection/no-event outcomes, state assertions, metadata/identity assertions, cancellation, deterministic clock/id providers, and readable failure diagnostics for a `Given(events).When(command).Then(events)` workflow
**And** it distinguishes proposed API shape from approved compatibility surface and does not force domain tests to parse platform persistence records or host a Server process.

**Given** historical events initialize an aggregate
**When** replay semantics are designed
**Then** the artifact defines event ordering, version/sequence continuity, handler discovery, unsupported event/handler behavior, replay determinism, Apply-side-effect expectations, duplicate-input handling, and optional snapshot/versioning boundaries
**And** it does not silently ignore unknown events, reorder input, synthesize missing identity, accept non-deterministic replay, or claim upcasting behavior before its separate specification is approved.

**Given** a command is exercised
**When** emitted events or rejection are evaluated
**Then** the artifact defines how tenant/domain/aggregate, message, correlation/causation, sequence, timestamp, command result, rejection type, and corrective action are supplied or asserted under stable EventStore contracts
**And** a fixture-generated default cannot conceal malformed identity, duplicate events, incorrect metadata, an unsupported command shape, or a domain rejection represented as infrastructure failure.

**Given** package placement is selected
**When** dependency and target-framework graphs are validated
**Then** the artifact names the intended package/project owner, public-versus-internal surface, source/package-mode behavior, target frameworks, and allowed dependency direction so a domain module can consume the kit without `Hexalith.EventStore.Server`, AppHost, DAPR runtime, provider, or Admin dependencies
**And** common test-framework adapters remain optional or isolated so the core fixture does not force one runner/assertion library or make production assemblies depend on test packages.

**Given** the deterministic kit is used successfully
**When** its proof claim is reported
**Then** documentation states that it proves domain replay/decision contracts under supplied fixtures and identifies live serialization, gateway authorization, actor concurrency, DAPR persistence, broker delivery, provider behavior, and deployment as excluded higher-tier boundaries
**And** passing kit tests cannot substitute for Story 7.11 persisted read-back, live-sidecar, full-Aspire, browser, provider-conformance, or release evidence.

**Given** a future implementation story is proposed
**When** readiness is assessed
**Then** it requires approved API/package design, compatibility/versioning policy, representative domain consumers, self-test matrix, migration guidance, diagnostics examples, performance bounds for large histories, and removal/disposition of overlapping helpers
**And** this backlog artifact or Story 7.17 completion authorizes no new package, public API, dependency, generator, or domain-test rewrite.

**Given** Story 7.17 planning completion is asserted
**When** `_bmad-output/planning-artifacts/backlog/kit-1-aggregate-test-kit.md`, its metadata, source-story link, and sprint ledger are independently validated
**Then** scope, non-goals, dependencies, risks, proposed fixture semantics, package boundary, proof limitations, decision gates, and validation expectations are present and internally consistent, with `source_story: 7.17`
**And** artifact and ledger statuses no longer contradict one another, all references resolve, and no code, package, dependency, solution membership, or test execution behavior is changed by this planning story.

### Story 7.18: REST Generator Hardening Backlog

As a product owner,
I want remaining REST generator hardening tracked independently,
So that diagnostics, incrementality, authorization, request limits, safe errors, and binding edge cases are not lost after proof stories complete.

**Requirements coverage:** Primary ownership of FR35's REST generator-hardening planning slice.

**Architecture constraints:** AD-4, AD-11–AD-13, and AD-17. Generated controllers remain in dedicated external API hosts, source/package compatibility stays catalog-governed, high-risk claims require production-path evidence, and successful command `Location` is absolute, gateway-authoritative, and fail-closed.

**UX coverage:** No direct UX requirement applies. Interactive UI hosts remain typed-client consumers and must not acquire generated or hand-written per-message MVC controllers.

**Dependencies:** Completed Epic D/Epic 2 generator proof and review evidence, the adopted AD-17 status-location policy, current gateway ProblemDetails/authorization contracts, and the named generator/contract test infrastructure. Future runtime work still requires separately approved implementation stories.

**Current reconciliation:** `_bmad-output/planning-artifacts/backlog/rest-generator-hardening.md` exists and the sprint ledger marks Story 7.18 done as planning work, but its front matter remains `status: draft`. It correctly preserves a resolved first wave and inventories six second-wave items with source/test targets, yet still describes the S2 command-status `Location` policy as open even though AD-17 has since adopted the authoritative rule. Completion must reconcile that drift and status without reopening completed fixes or changing generator/runtime code.

**Acceptance Criteria:**

**Given** the REST-GEN-HARDENING artifact is reviewed
**When** source evidence and current architecture are reconciled
**Then** it retains scope, non-goals, dependencies, risks, validation expectations, source-story/deferred-work links, resolved-first-wave evidence, and a closed inventory of remaining hardening items
**And** every path, story, diagnostic id, architecture reference, and policy statement resolves to current repository authority rather than a superseded review note or open decision.

**Given** first-wave hardening is already implemented
**When** the backlog is updated
**Then** unsupported contract-shape diagnostics, case-insensitive duplicate JSON-name handling, invalid binding diagnostics, route-template constraint parsing, referenced-contract incrementality, API-scope filtering, authorization, and generated error-semantic fixes remain identified as closed with their evidence references
**And** they are not duplicated into the remaining-work inventory, relabeled unimplemented, weakened, or used to claim that later items are also complete.

**Given** second-wave items S1–S6 remain
**When** their planning rows are validated
**Then** each records stable id, exact gap, affected contract, target source artifact/member, target test artifact/tier, dependency, risk, intended policy, completion evidence, owner, lifecycle, and relationship to existing behavior
**And** the inventory explicitly covers the canonical command request-size limit, command-status `Location`, support-safe query errors, allowlisted domain-rejection extensions, invalid tenant-source behavior, and runtime/generator binding-validation parity.

**Given** S2 is reconciled with adopted AD-17
**When** its intended policy is read
**Then** a generated command action may emit `Location` only for successful `202`, as an absolute gateway-authoritative configured command-status URI, and omits it when the target is absent or invalid; a dedicated external API host exposes no competing status authority
**And** the artifact no longer calls that policy undecided or permits the historic hard-coded relative `/api/v1/commands/status/{id}` behavior.

**Given** future diagnostics or generated output change
**When** an implementation story is proposed
**Then** its gate requires stable diagnostic ids/messages/locations, source and referenced-contract cases, deterministic incremental-generator behavior, compile-and-exercise output tests, route/body/tenant negatives, authorization, request ceiling, cursor/ETag behavior, safe ProblemDetails, and source/package compatibility
**And** source-string snapshots or endpoint status alone cannot prove runtime authorization, gateway routing, persisted command outcome, or support-safe failure behavior where a higher-tier boundary applies.

**Given** generated-host boundaries are reviewed
**When** remaining work is decomposed
**Then** each implementation unit preserves dedicated external API host ownership, the gateway policy edge, typed shared contracts, no local persistence/handler bypass, and no generated controller in Admin.UI or another interactive UI host
**And** generator convenience cannot introduce a competing command-status endpoint, decode opaque cursors/ETags, expose raw exception text, trust route/body tenant mismatch, or drop approved safe rejection metadata silently.

**Given** a listed item is implemented, rejected, superseded, or split later
**When** its lifecycle changes
**Then** the artifact records the approving story/decision, exact code/tests/evidence, residual scope, compatibility effect, and disposition of its original row while preserving audit history
**And** completion is not inferred from a related epic, diagnostic with a similar name, green mock test, or removal of the backlog text.

**Given** Story 7.18 planning completion is asserted
**When** `_bmad-output/planning-artifacts/backlog/rest-generator-hardening.md`, metadata, S1–S6 matrix, linked evidence, AD-17 reconciliation, source-story link, and sprint ledger are independently validated
**Then** resolved and open work are unambiguous, all remaining items have named implementation/test destinations and authority, and `source_story: 7.18` is internally consistent
**And** artifact and ledger statuses no longer contradict one another, no completed fix is reopened, and no generator, contract, host, package, route, or runtime behavior is changed by this planning story.

### Story 7.19: Admin Typed-Client And Evidence-State Integration

As an EventStore operator,
I want every dashboard flow to use typed clients and authoritative evidence states,
So that acceptance, freshness signals, and unavailable operations are never presented as completed work.

**Requirements coverage:** Primary NFR15 and UX-DR10–UX-DR21, UX-DR24–UX-DR31 and UX-DR38–UX-DR41. Owns typed-client and evidence-state integration for FR34-C11; supporting FR13/FR15 typed-client boundaries, NFR1–NFR2 security, and NFR16 high-risk evidence.

**Architecture constraints:** AD-3, AD-8, AD-10, AD-12, AD-14, AD-15, AD-20, and AD-21. The UI is an external typed-client adapter, notifications are freshness signals only, lifecycle claims require route-bound provenance, rebuilds preserve the last complete model, and mutation success requires authoritative evidence.

**UX coverage:** Primary ownership of the operational shell/header content, summaries, filters, evidence grids, state badges/banners, mutation dialogs, panels, command lifecycle, projection freshness/gating, loading/SignalR/denial/empty/validation/rebuild/security states, and dead-letter, tenant-access, and command-investigation journeys. Story 7.14 owns host/tabs/routes; Story 7.4 owns deferred-operation honesty; Story 7.20 owns theme-token, accessibility, localization, and responsive conformance.

**Dependencies:** Stories 7.1–7.5 for poison handling, claims, audit, deferred behavior, and shared typed clients; Story 7.14 for the canonical dashboard shell/routes; Stories 1.2, 1.14, 2.8, 4.4, and 5.2 for authoritative query/projection, erasure, notification, publisher-recovery, and authorization evidence consumed by the UI.

**Current reconciliation:** Story 7.19 remains backlog. Admin.UI already contains many partial pages and Fluent components for skeletons, issue banners, stat cards, grids, projection badges, detail panels, command pipelines, empty/denied states, polling, and SignalR connectivity. Those surfaces are still distributed across numerous per-feature `Admin*ApiClient` wrappers and legacy routes, with uneven provenance/mutation semantics and fake deferred forms addressed by Stories 7.4, 7.5, and 7.14. This story is the single integration unit that turns the retained components into one authoritative operator model rather than a wholesale second UI rewrite.

**Acceptance Criteria:**

**Given** every Overview, Commands, Streams & Events, Projections, Tenants & Access, Topology, Storage & Snapshots, Recovery, Deferred & Backlog, and Settings surface is inventoried
**When** its data and action boundary is validated
**Then** each query and mutation uses the applicable Story 7.5 typed-client facet and typed outcome from one composition root, with an explicit route, tenant/scope, authorization, provenance, freshness, and error contract
**And** no page or component owns raw URLs/JSON/ProblemDetails mapping, direct handler/actor/store/broker/DAPR calls, per-message controllers, parallel legacy transport, or UI-synthesized authority.

**Given** the dashboard shell and active tab render
**When** environment, tenant, and connection context is available or changes
**Then** the Fluent-themed app bar/content header shows a focusable direct work-surface title, current authorized environment and tenant scope, connection/freshness state, last successful refresh when applicable, and bounded support-safe utility actions
**And** it uses no hero copy, hidden scope, raw endpoint/claim/token detail, false global-health inference, or tenant selection outside the current authorized set.

**Given** a tab displays operational evidence
**When** its summaries, filters, grids, badges, banners, and drill-in controls render
**Then** summaries pair each value with evidence state; Fluent inputs sit above the grid they affect and persist safe useful filters in the URL; dense Fluent/FrontComposer grids support applicable sort/filter/page/detail behavior; badges include readable canonical states; and issue banners name affected visible scope, consequence, and safe next action
**And** multi-section details use one approved drawer/dialog/panel with a primary expanded accordion section, while denied filters, hidden rows, raw payloads, decorative cards, color-only meaning, and a grid concealed as the sole accordion content are forbidden.

**Given** command lifecycle evidence is returned
**When** a command is inspected or a mutation progresses
**Then** the compact lifecycle tracker distinguishes `Received`, `Processing`, `EventsStored`, `EventsPublished`, `Completed`, `Rejected`, `PublishFailed`, and `TimedOut`, correlates only safe stable identifiers, and shows the evidence source and observation time
**And** HTTP `202`, a generated operation id, transport success, one stored event, SignalR, a toast, or elapsed time cannot be relabeled `Completed` without the route's authoritative terminal evidence.

**Given** query/projection metadata is rendered
**When** route provenance is `ProjectionBacked`, `HandlerComputed`, missing, invalid, or unknown
**Then** `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly` render only from valid projection-backed lifecycle evidence; every other provenance renders `Unknown`; each state includes its operational consequence and observation/freshness time
**And** ETag, cursor, cache hit, response age, SignalR, or locally computed data never proves projection version/currentness, `LocalOnly` never counts as confirmed success, and opaque ETags/cursors are neither displayed nor parsed.

**Given** a projection is rebuilding or evidence is no longer current
**When** the dashboard refreshes
**Then** the last complete live model remains visible only with an explicit rebuilding/stale/degraded label and timestamp, bounded progress is shown only when authoritative progress exists, and mutations are disabled by default for every state except authoritative `Current`
**And** an exception requires a named consumer owner, exact allowed operation/state, risk rationale, expiry/review point, and automated tests; stale partial rebuild output or locally staged state is never promoted as live.

**Given** a page is cold-loading, refreshing, disconnected, or the Admin API is unavailable
**When** state transitions occur
**Then** layout-matching skeletons represent cold loading, explicit refresh/polling fetches authoritative evidence, SignalR only marks freshness and triggers a bounded refetch, a global issue banner communicates API unavailability, and last-known data appears only with stale scope/time labels
**And** disconnected/reconnected events do not imply service failure/recovery or mutation completion, repeated notifications are coalesced/bounded, and unavailable/timeout/cancelled never becomes empty or success.

**Given** a state-mutating Admin action is available and authorized
**When** an operator validates, submits, confirms, cancels, or revisits it
**Then** a Fluent dialog shows exact target, current tenant/environment, permission context, effect, expected evidence, risk, and cancellation; inline validation blocks malformed/oversized input; and the UI follows validation → submit → accepted → evidence pending → projection-confirmed or terminal non-success
**And** Story 7.3 audit intent/disposition remains attributable, raw payloads are not echoed, EventStore identifiers are described by their actual shape rather than as GUIDs, retries preserve stable operation identity, and optimistic success/toasts cannot bypass confirmation.

**Given** access is unauthenticated, denied, expired, wrong-scope, or revoked during a page load or action
**When** the outcome is displayed
**Then** the UI fails closed with an accessible denied label, safe route/action context, bounded next action, focus return to the initiator, cleared protected/transient state, and no mutation or background retry
**And** status, copy, filters, autocomplete, counts, empty states, cached rows, palette entries, and timing do not confirm whether an inaccessible tenant, user, stream, projection, service, setting, or operation exists.

**Given** an authorized visible scope contains no results
**When** an empty state renders
**Then** it identifies only the current visible tenant/domain/filter scope, distinguishes truly empty from unavailable/denied/stale/loading, offers a safe relevant next action, and retains only bounded support metadata
**And** bearer tokens, decoded JWTs, raw EventStore metadata or payloads, protected payloads, stack traces, cursors, ETags, secrets, connection strings, unbounded SignalR data, or unauthorized identities never render or enter client logs/telemetry.

**Given** the Recovery tab reports dead letters
**When** the incident-recovery journey runs
**Then** it shows count, oldest age, affected authorized tenant/domain, failure category, freshness/evidence source, protected detail, and role-gated retry/archive choices; confirmation creates an audited stable operation, shows accepted/evidence-pending, then verifies the authoritative dead-letter disposition/count and safe audit evidence
**And** no raw payload/stack trace is disclosed, an HTTP response or notification cannot prove recovery, a failed/unknown retry remains non-success, and the UI does not recommend duplicate command resubmission as recovery.

**Given** an authorized administrator changes tenant access
**When** the tenant-access journey runs
**Then** the UI filters only visible scope, requires authoritative-current evidence, confirms exact tenant/user/role and effect, submits through the typed mutation contract, shows accepted/evidence-pending, and confirms only after the authoritative role projection plus attributable audit agree
**And** concurrent/stale evidence, revoked permission, denial, ambiguity, timeout, or mismatched audit leaves a non-success state and does not disclose hidden tenants/users or preserve an optimistic role display.

**Given** an operator investigates a command
**When** a safe message or correlation identifier is searched
**Then** the journey distinguishes received/processing, stored versus published events, command terminal state, protected stream linkage, projection freshness, and committed-but-unpublished recovery posture using typed authoritative evidence
**And** it does not expose payload/metadata internals, infer publication from storage, infer projection success from publication, reveal cross-tenant matches, or tell the operator to resubmit a committed command whose publication needs recovery.

**Given** a deferred/backlog feature or unavailable backend contract is encountered
**When** the dashboard, route, palette, or detail panel evaluates it
**Then** Story 7.4's hidden/disabled/read-only or real-`501` matrix and exact “Unavailable in this release.” copy are preserved with safe tracking context
**And** integrating the dashboard does not revive backup, restore, import, compaction, GDPR erasure, OIDC login, test-kit, or generator-hardening forms, fabricate progress, or synthesize successful typed results.

**Given** Story 7.19 completion is requested
**When** typed-client contract/component tests, route/tab content inventory, provenance/lifecycle fixtures, cold/stale/unavailable/SignalR transitions, mutation state-machine and audit tests, denial/redaction/empty-state negatives, and full dead-letter, tenant-access, and command-investigation browser journeys run against the appropriate real host/persisted-evidence lanes
**Then** every dashboard flow uses one typed boundary, reports only authoritative evidence, and the three critical journeys reach correct confirmed or explicit non-success outcomes with safe attribution
**And** Admin.UI Release build and focused host/browser tests pass with no per-page transport duplication, fake completion, cross-tenant disclosure, raw sensitive data, unexpected skips, or warnings.

**Given** Admin actor inspection has no configured owner binding, or the owning Dapr path is denied, timed out or unavailable
**When** the typed Admin result is rendered
**Then** the existing unavailable/unknown evidence treatment is used without displaying a found actor, successful empty stream, NotFound or healthy ownership claim
**And** bounded reason/source metadata, existing tenant/role authorization, snapshot/payload redaction and cancellation remain intact; available and authoritative-not-found controls through the valid owner path still pass, without direct database/private actor-key access or new UI endpoints.

### Story 7.20: Admin Accessibility Localization And Responsive Conformance

As an EventStore operator,
I want the canonical dashboard usable across accessibility, locale, and supported viewport conditions,
So that operational evidence remains understandable without a parallel UI implementation.

**Requirements coverage:** Primary FR34-C11 and UX-DR6–UX-DR9 plus UX-DR32–UX-DR37. At clause closure, bind Story 7.14’s shell and route evidence, Story 7.19’s operator journeys and evidence states, and Story 7.20’s governance, accessibility, localization and responsive conformance results. Supports NFR15 operational honesty and NFR16 high-risk evidence.

**Architecture constraints:** AD-12 and AD-21. Conformance applies to the one existing Admin.UI host and closed canonical route/component inventories, uses FrontComposer/Fluent UI V5 rather than a local design system, and preserves authoritative evidence semantics under assistive technology, localization, and layout changes.

**UX coverage:** Primary ownership of Fluent theme roles, contrast, typography, density, keyboard/focus/assistive behavior, reduced motion/live regions, stable selectors, resource-backed complete-string localization, three viewport bands, and narrow-screen mutation disposition. Story 7.19 remains owner of business state and journeys; conformance cannot change their meaning.

**Dependencies:** Story 7.19 and the Story 7.14 closed route/tab manifest provide the complete surfaces and states this story must validate.

**Current reconciliation:** Story 7.20 remains backlog. Admin.UI already has partial skip-link, semantic markup, keyboard activation, focus, live-region, responsive media-query, forced-colors, reduced-motion, viewport, and Fluent-only governance coverage. It has no `.resx` resources or localization registration, still contains hard-coded/custom palettes and component colors, retains skipped browser accessibility scaffolds, and references a nonexistent `perf-lab.yml` from a smoke-test comment. No measured production baseline supports a quantitative UI-performance release budget.

**Acceptance Criteria:**

**Given** Story 7.14's route/tab manifest and Story 7.19's component/state/journey inventory
**When** the conformance matrix is generated
**Then** every canonical tab, deep link, header, summary, filter, grid, badge, banner, lifecycle/freshness state, detail/accordion, dialog, palette state, loading/empty/denied/unavailable/error state, and critical journey maps to accessibility, locale, viewport, selector, and test evidence
**And** a removed legacy duplicate, hidden deferred control, or unsupported route is represented by its canonical redirect/disabled-state obligation rather than silently omitted or implemented as a parallel surface.

**Given** light, dark, system, and forced/high-contrast themes are active
**When** every canonical surface and state renders
**Then** accent, neutral layers, foreground, border, focus, and Success/Warning/Danger/Neutral/lifecycle treatment inherit FrontComposer/Fluent UI V5 roles and each status includes readable text meeting WCAG 2.2 AA contrast
**And** captured hex/rgb colors, gradients, custom brand/status palettes, Fluent-v4/FAST tokens, redefined theme primitives, decorative color bands, custom shadows, and color-only meaning are removed or replaced by a documented upstream-token exception validated in all themes.

**Given** typography and layout density are inspected
**When** pages, panels, dialogs, grids, and utilities render
**Then** Fluent/FrontComposer text roles use Segoe UI with system fallbacks, titles are direct focusable work-surface nouns, metadata uses approved roles, and 4px density yields 8px control gaps, 16px repeated-summary gaps, and 24px region gaps through component parameters/tokens
**And** no local heading ramp, negative letter spacing, marketing hero, oversized/decorative card, unnecessary nested card, floating section, or custom pill substitutes for a Fluent primitive.

**Given** an operator uses keyboard, screen reader, zoom, reflow, high contrast, or text-only status cues
**When** all canonical tabs, grids, filters, accordions, dialogs, detail panels, palette results, and actions are exercised
**Then** every function is operable in logical order; exactly one page title is focusable; the host skip link reaches dashboard content; names, roles, values, validation associations, row context, dialog modality, and state text are exposed; and focus moves/restores predictably after navigation, confirmation, cancellation, denial, and failure
**And** there is no keyboard trap, inaccessible custom SVG/chart/grid control, hover-only information, focus loss, duplicate landmark/title, disabled-control dead end, or inaccessible replacement for visible text.

**Given** motion preferences and asynchronous state changes are evaluated
**When** loading, accepted, evidence-pending, confirmed, freshness, denial, validation, or terminal failure transitions occur
**Then** reduced-motion disables nonessential animation without hiding progress/state, polite live regions announce accepted/evidence-pending/confirmed and freshness changes, assertive regions announce terminal failure/access denial/rejected destructive actions, and validation uses inline association plus a polite summary
**And** repeated polling/SignalR events are deduplicated or throttled so they do not flood assistive technology, while motion or animation never carries the only state meaning.

**Given** automated tests locate canonical controls and evidence
**When** copy, locale, Fluent rendering, or component internals change
**Then** dashboard tabs, filters, badges/states, dialogs/actions, grids/rows, banners, and journey checkpoints expose unique stable `data-testid` and canonical state identifiers appropriate to their scope
**And** tests do not primarily select translated text, CSS presentation, DOM position, generated Fluent internals, colors, timing sleeps, or opaque identifiers such as cursors/ETags.

**Given** the UI runs under every configured supported locale plus a diagnostic pseudo-locale
**When** the closed visible-copy inventory renders
**Then** titles, labels, actions, validation, banners, statuses, dialog copy, dates/numbers, empty/denied/error/deferred states, accessible names, and live-region announcements come from resource-backed complete strings with culture-aware formatting and tested fallback
**And** there is no runtime sentence/clause concatenation, English-only plural grammar, split translatable phrase, hard-coded visible English outside an approved invariant, or translation of tenant/domain/aggregate/message/correlation identifiers and other raw contractual identities.

**Given** the viewport is `>=1280px`
**When** every canonical surface is exercised at representative width, zoom, and content-length extremes
**Then** full host navigation, horizontal dashboard tabs, applicable full grid columns, dense filters, and detail interactions remain visible and usable without content overlap or clipped evidence
**And** responsive code does not infer authorization, evidence state, or feature availability from viewport width.

**Given** the viewport is `960–1279px`
**When** every canonical surface is exercised
**Then** host navigation compacts, tabs may scroll horizontally with keyboard/assistive affordances, secondary metadata moves to the owning detail panel, and all read/triage/action state remains reachable
**And** critical tenant/environment/freshness context, row identity, status text, confirmation evidence, or safe recovery action is not dropped merely to fit the layout.

**Given** the viewport is `<960px`
**When** every canonical surface is exercised at representative narrow widths and zoom
**Then** host navigation collapses accessibly, tabs and dense evidence remain navigable, incident triage/status/simple recovery visibility remain usable, and primary reading order does not require two-dimensional scrolling except within an explicitly labeled data-grid region
**And** no desktop-only duplicate page, hidden-only action, clipped dialog, off-screen focus target, or inaccessible hover detail is introduced.

**Given** a mutation is available on a narrow screen
**When** its complete target, permission, risk, validation, acceptance, pending, and terminal-evidence flow is assessed
**Then** it either remains fully usable in a viewport-sized Fluent dialog, is disabled with a specific resource-backed reason, or renders a support-safe desktop-required state with a usable cancel/back path
**And** the layout cannot shorten confirmation identity/effect, bypass Story 7.19 freshness/authorization/audit gates, or leave an operator in an accepted operation with no visible evidence state.

**Given** automated and manual accessibility evidence is produced
**When** WCAG 2.2 AA conformance is evaluated
**Then** component tests, semantic/governance scans, axe or equivalent browser scans, keyboard-only journeys, screen-reader-oriented name/role/live-region assertions, contrast/forced-color checks, zoom/reflow, and representative manual findings cover the full matrix with defects and exceptions owner-bound
**And** skipped, empty, quarantined, or unavailable browser cases follow Story 7.13 accountability and cannot be reported as passing conformance.

**Given** performance evidence is considered at conformance closure
**When** workflows, tests, and documentation are inspected
**Then** stale references to nonexistent performance jobs are corrected, any actual advisory evidence follows Story 7.13, and the absence of a quantitative UI budget remains a dated owner-bound follow-up until a measured production baseline and approved workload exist
**And** no arbitrary render time, bundle size, Lighthouse score, latency, or throughput threshold becomes a release gate, while accessibility, responsiveness, loading honesty, support safety, and cancellation bounds remain fully enforceable.

**Given** Story 7.20 completion is requested
**When** the full conformance matrix runs across locales, pseudo-locale, themes, forced colors, reduced motion, keyboard/focus/live regions, stable selectors, all three viewport bands, narrow-screen mutation dispositions, and Story 7.19 critical journeys
**Then** the single canonical dashboard remains understandable and operable with authoritative state semantics under every supported condition, and retained evidence identifies exact revision/browser/tool/viewport/locale
**And** Admin.UI Release build, component/governance/browser suites, resource completeness scans, and CSS/token scans pass with no unexpected skips, untranslated or concatenated copy, hard-coded design palette, accessibility violation, parallel UI, or invented performance gate.

### Story 7.21: Crypto-Shred Boundary Documentation And Evidence

As a security owner,
I want the MVP's crypto-shred boundary documented and guarded,
So that no MVP surface claims crypto-shred guarantees that only post-MVP payload protection could provide.

**Requirements coverage:** Primary NFR17-C5. Supporting: Epic 8, which cannot substitute for this MVP ownership.

**Architecture constraints:** None new.

**Dependencies:** The owner’s scoped authorization recorded in the owning spec under AD-12 for gate G-NFR-OWNERSHIP.

**Acceptance Criteria:**

**Given** the boundary document at the path this story binds
**When** it is reviewed
**Then** it states what the existing Contracts and Admin crypto-shredding seams cover, and that the Epic 8 engine, physical erasure, and production key custody are not covered
**And** its content digest and review are recorded.

**Given** MVP documentation and public surfaces
**When** the guard bound by this story runs
**Then** it fails on any claim of crypto-shred beyond the documented boundary
**And** a seeded overclaim proves the guard fails.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md` as the NFR17-C5 owner.

### Story 7.22: Production Restore Posture Including Scheduler State

As a platform operator,
I want a written restore posture for production state, proven by a restore drill,
So that a restore never re-admits a consumed idempotency key, repeats a global position, or silently loses reminders.

**Requirements coverage:** Supporting FR34, NFR7, and NFR16. No primary FR or NFR claim. Owns the restore-posture input that AD-26 requires before any `production-promoted` record. Numeric RTO and RPO targets, retention, and environment promotion stay with Platform Operations and are not inferred here.

**Architecture constraints:** AD-26 (production proof mechanics; the target stays `[ASSUMPTION]`), AD-5, AD-6, AD-12, and AD-25.

**Execution ownership (2026-11-09 course correction).** EventStore owns this story's module semantics, logical Dapr capability requirements, declarations, code/configuration consumption and application assertions. Hexalith.Platform owns concrete shared infrastructure composition, provisioning/lifecycle, provider/component configuration and execution of profile-specific qualification, fault injection, custody/restore and migration rehearsal as applicable. Module tests consume Platform-supplied run-owned endpoints and exact loaded identities, and acceptance readback uses the supported Dapr/owning-actor boundary. This clarifies earlier execution-ownership wording without completing the story, accepting a missing capability, changing a provider/pin or authorizing migration/deployment; separately governed production execution remains gated.

**Dependencies:** Restore design and disposable drills consume Story 3.21's exact candidate runtime/scheduler/placement evidence without waiting for the parent to be done; Story 3.17 and the gate owner’s scoped authorization recorded in the Story 7.22 spec under AD-12 still apply. The owner binds the accepted restore-posture digest only in AD-26 ratification or an approved replacement. Story 7.22 completion and Story 3.19 issuance retain their authority/profile gates. Candidate component/render preparation may precede selection, but selected parity and Story 4.16's final append/conflict-protection proof use the ratified profile. No restore invariant or production gate is removed.

**Acceptance Criteria:**

**Given** every per-app actor-state component/physical target and separately scoped operational/read-model target in the production profile, including protected actor revisions and authorized-erasure completion state coupled to event history, admission and fence state, the global-position allocator, read models and checkpoints, DAPR scheduler state for reminders and jobs, and placement
**When** the restore posture is written
**Then** it states, for each, the backup method (a platform operation, never application code), the consistency point, and the restore order
**And** it names the states that may never be restored on their own.

**Given** a restore drill on the production-equivalent profile to a point before later commands
**When** the restored system serves traffic
**Then** no consumed idempotency key is re-admitted, no fence is reissued, no `GlobalPosition` repeats, and reminders and jobs are restored or re-registered as declared
**And** any invariant the posture cannot guarantee is declared as a restore prohibition, and end state is read back through Dapr paths.

**Given** the protected actor revision and authorized-erasure completion state introduced by Story 4.16
**When** restore, legacy initialization or rollback is rehearsed
**Then** no old revision is restored beside newer events, no erased history is recreated by a stale writer and no downgraded runtime admits unguarded protected writes
**And** inconsistent restore combinations are prohibited and final readback uses the owning Dapr actor boundary; 5.6/5.7 retain their migration and rollback ownership.

**Given** the owner's AD-26 record naming the restore posture
**When** the story binds it
**Then** the posture digest goes to the Story 3.19 profile
**And** until that record exists, the validator reports a truthful FAIL and the story is not `done`.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 2). No restore-posture artifact exists.

### Story 7.23: Preserve Stream Identity And Committed Activity Counts

As an operator, I want recent activity to show a stream's actual head even after its summary leaves the bounded list.

**Requirements coverage:** Supports FR34-C1 and NFR16. Story 5.15 owns storage scope keys and their migration. Share that contract when updating the same tracker.

#### Acceptance criteria

- Compare aggregate IDs with their case-sensitive identity semantics across recent and hot-stream lists. Use authoritative committed sequence and count evidence for the addressed stream, retaining the existing tenant and domain normalization. A missing list entry is insufficient evidence of a new stream.
- Test two case-only aggregate IDs, a stream at sequence 7 evicted from a small bounded list and re-entering at 8, a repeated notification and an older notification after a newer one. Compare the summaries and relevant totals against persisted stream truth. Re-entry and replay must neither reset the head nor inflate counts.
- Measure Dapr operations and command-path latency using the same workload and named profile before and after the targeted change. Record workload, sample size and latency distribution. Consider asynchronous projection only if measured command-path cost warrants the delivery, replay and observability work.

<!-- Epic 7 story set confirmed complete for planning. -->

## Epic 8: Domains Can Opt Into Portable Payload Protection - Post-MVP

Domain modules can opt into an EventStore-owned, provider-neutral payload-protection engine with stable formats, production backend proof, compatibility, release provenance, and rollback evidence.

**Independent delivery tracks:**

- **8A — Authority and frozen contracts:** Stories 8.1–8.2 establish the content-bound security authority, additive public contracts, and independently reproducible golden vectors. Story 8.1 authorizes only Story 8.2 for its exact approved digest.
- **8B — Provider-neutral implementation:** Stories 8.3–8.5 implement the non-packable core, historical/mixed readers, and policy/key-lifecycle mechanics. Stories 8.4 and 8.5 may proceed in parallel only after Story 8.3 closes.
- **8C — Selected-backend conformance and Server path:** Story 8.12 follows compatible 8.4/8.5 evidence and the accepted latest-runtime input, qualifies stock Dapr Cryptography with Kubernetes software KEKs and versioned key records, and precedes 8.7 Server integration. Azure 8.6 remains incomplete/deferred under its retained profile; it is not a prerequisite for this selected on-premises path.
- **8D — Release, consumer parity, and rollback:** Stories 8.8–8.10 release the selected Dapr-path engine through the atomic 14-to-15 inventory gate, obtain separate Parties authority for dual-provider proof, and rehearse rollback after real `pdenc-v2` writes with every written key-record schema supported. The Azure companion stays non-packable and deferred.
- **8E — G5 closure:** Story 8.11 alone assembles the immutable evidence packet and may close G5 after every preceding technical, release, consumer, rollback, and approval gate passes.

The epic remains additive, opt-in, post-MVP, and disabled by default. No story may start from epic approval alone: it must validate the exact approved normative digest and every dependency shown above. Production credentials/resources, external publication, Parties mutations, and G5 approval each require their separately bound authority.

**Approved course correction (2026-11-08).** The owner approved P1–P7 in [the Dapr/Kubernetes proposal](sprint-change-proposal-2026-11-08.md). Stock runtime/CLI 1.19.1 and SDK 1.19.0 are the qualification targets. The existing base security specification, frozen 8.7 OpenBao intent, supplements and completed 8.1–8.5 evidence remain byte-bound to their original scopes. The selected successor requires a new exact schema/custody/authority supplement in 8.12; no old Azure/OpenBao approval is transferred. Profile-specific predecessor obligations are reconciled explicitly there, preserving event/snapshot pdenc-v2/AAD, typed outcomes, actor transactions, capacity, erasure, historical reads, restore and rollback. Planning approval neither qualifies the Alpha crypto component nor starts a custom runtime, infrastructure operation, release or G5 closure. Story execution order is 8.12 before 8.7 despite numbering.

### Story 8.1: Shared Payload-Protection Security Spec And ADR

As a platform security owner,
I want the shared payload-protection ownership and durable security contract approved before implementation,
So that the engine cannot make story-local choices that strand persisted history or weaken key custody.

**Requirements coverage:** Primary ownership of FR37's security-specification and authorization slice; supporting NFR1–NFR4, NFR7, NFR9–NFR12, NFR16–NFR17, and NFR19 by freezing their payload-protection boundaries before implementation.

**Architecture constraints:** AD-13 and AD-23. EventStore owns reusable engine/formats/mechanics, providers/operators retain production key custody, Parties retains domain legal policy and UX, and the content-bound approval gate—not story or ledger status—authorizes the next slice.

**UX coverage:** No direct UX implementation applies. The specification preserves Parties ownership of legal-policy UX/copy and defines support-safe/no-leak external and Admin boundaries without adding an EventStore UI.

**Dependencies:** No Epic 8 implementation dependency. The existing `IEventPayloadProtectionService`, provider-neutral metadata/outcome/workflow/redaction contracts, Story 22.7 preservation inventory, current 14-package manifest, and exact inspected EventStore/Parties source identities are specification inputs only.

**Current reconciliation (2026-10-05):** Story 8.1 remains done as an authorization artifact. The unchanged shared spec is `approved-authorized` at normative SHA-256 `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e` and full-file SHA-256 `542f0b6e4ebe24c02a403ed7af511a03d1a4b6ef5c83b789254fbb055a563c82`. `AR-20260913-01` approves the replacement; `AR-20260914-01` approves 8.2 and authorizes 8.3. Historical `AR-20260801-01` remains evidence only for its original `0f841d5a72a0d0b10fa42a7e765b7282a810f3a5a2aa2b41da2001d17a054ae7` bytes. The non-packable core exists under in-progress 8.3; the production adapter remains absent/backlog. The [Dapr amendment](../implementation-artifacts/spec-shared-payload-protection-dapr-amendment-2026-10-05.md) is detached draft/unapproved, with no shared-authority rewrite or transferred approval. All later predecessor/G5 gates remain in force.

**Acceptance Criteria:**

**Given** the EventStore-owned optional engine is proposed
**When** ownership and package boundaries are reviewed
**Then** the normative specification fixes the provider-neutral engine and companion production-adapter packages, allowed dependency direction, opt-in/disabled behavior, EventStore responsibilities, provider/operator custody, Parties-retained legal/erasure/certificate/report/UX responsibilities, and the no-direct-domain-dependency boundary
**And** an interface, no-op, LocalDevelopment, in-memory, mock, DAPR secret store, or consumer-local implementation cannot satisfy production payload-protection proof or become a second durable-contract authority.

**Given** `pdenc-v2` will become durable data
**When** the wire and authenticated-data sections are validated
**Then** the specification freezes envelope/version/algorithm identifiers, AES-256-GCM parameters, nonce/tag representation, byte-stable 11-field AAD encoding, canonical property-path grammar/manifest, identity and key-version binding, bounds, parsing rules, and exact golden/negative/mutation vector registry
**And** ambiguity, alternate serialization, culture-dependent encoding, nonce reuse, cross-tenant/domain/aggregate/property substitution, metadata tampering, malformed/oversized data, or convenient implementation defaults fail closed rather than creating another format.

**Given** existing durable history must remain readable or explicitly bounded-unreadable
**When** compatibility and rollout are reviewed
**Then** `json+pdenc-v1`, `json-redacted`, legacy-unprotected, Story 22.7 metadata, protected snapshots, `pdenc-v2`, mixed history, unknown/opaque formats, rollout, downgrade, and rollback after v2 writes have exact routing and typed outcomes
**And** unreadable protected content never becomes plaintext, redacted success, absent data, skipped projection input, advanced checkpoint, or silently downgraded output.

**Given** policy and key lifecycle are shared while legal decisions remain domain-owned
**When** public seams and operational mechanics are frozen
**Then** `PersonalDataAttribute`, `IPersonalDataPolicy`, `IErasureStateProvider`, context/result types, discovery rules, key/state paths, record/index/fence/lease/operation shapes, actor/reminder/metric names, wrapping/rotation/erasure/cache/resilience/audit/reconciliation behavior, versioning, and buffer ownership/zeroing rules are exact
**And** EventStore does not decide Parties legal basis, retention, erasure orchestration, certificate/report meaning, Art.20/Art.30 behavior, or user-facing copy.

**Given** a real production backend is required
**When** backend selection and custody restrictions are approved
**Then** Azure Key Vault is selected for the companion adapter, workload identity and exact-version cryptographic operations are required, runtime identities cannot administer/export KEKs, operator/IaC provisioning remains separately authorized, and real isolated service conformance is assigned to Story 8.6
**And** the specification creates no Azure resource, credential, secret, client registration, network rule, production key, or claim that application/provider configuration shape alone is conformance evidence.

**Given** the security and operational threat model is reviewed
**When** misuse, failure, and data-flow boundaries are inspected
**Then** cross-scope substitution, nonce/path ambiguity, metadata/envelope mutation, provider denial/missing/deleted/unavailable/throttled state, lifecycle races, cache staleness, crash/restart, rollback/downgrade, excessive identity, evidence overclaim, and every external/Admin/telemetry/export surface map to preventive controls, bounded outcomes, validation ids, and residual risks
**And** plaintext, key material, credentials, provider-private errors/identities, payloads, protected bytes, unsafe metadata, or sentinel encodings cannot leak through logs, traces, metrics, exceptions, ProblemDetails, Admin, evidence, exports, certificates, reports, or support bundles.

**Given** approval is requested for the frozen normative content
**When** the authorization algorithm runs
**Then** unique LF/no-BOM markers produce the recorded SHA-256, incorporated fixture/vector hashes match, OD-01–OD-06 have no open material finding, every mandatory role is named/dated `Approved` for that same digest, and residual risks are explicitly accepted
**And** author self-review, group aliases, story completion, issue status, planning approval, boolean flags, implied silence, a different digest, or a changed normative byte cannot grant authorization.

**Given** replacement approval `AR-20260913-01` and successor packet `AR-20260914-01` are verified
**When** its reviewer identity, timestamp, digest, source identities, vector environments/results, findings, accepted risks, roles, and final disposition are compared with the normative rules
**Then** the replacement approval authorizes only bounded 8.2 work, and the separate successor packet approves 8.2 and authorizes only bounded 8.3 under its frozen intent
**And** no packet authorizes 8.4–8.11, the new Dapr amendment, provisioning, package/release mutation, Server enablement, Parties edits, provider credentials, deletion of the rollback path or G5.

**Given** current repository sources have advanced beyond the inspected Story 8.1 baselines
**When** Story 8.2 activation is considered
**Then** Story 8.2 must reverify the exact approved digest, current public/source compatibility, fixture identities, manifest/package baseline, and every relevant preservation seam before editing code and retain evidence of any compatible drift
**And** current drift is not silently absorbed into Story 8.1 approval; a normative gap or incompatible source change returns to the ADR, invalidates dependent authorization as required, and blocks implementation.

**Given** Story 8.1 completion is validated
**When** artifact structure/traceability, marker/digest, vector registry, two-toolchain plus independent reproduction, source register, ownership/package/custody, compatibility, threat/no-leak, sequence, and detached approval checks run
**Then** the exact approved artifact remains `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md`, its current digest and authority are reproducible, and 8.2/8.3 authorization is bounded by the respective exact-content packets
**And** the package manifest remains 14, no engine/adapter/runtime/provider/Parties mutation is present, and no completion or G5 claim exceeds the content-bound evidence.

### Story 8.2: Payload-Protection Contracts And Golden Vectors

As a platform security owner,
I want stable payload-protection contracts and independent golden vectors,
So that later engine slices implement one byte-exact durable protocol.

**Requirements coverage:** Primary ownership of FR37's additive public-contract and golden-vector slice; supporting NFR7 and NFR12 compatibility plus NFR19 byte-stable/fail-closed semantics.

**Architecture constraints:** AD-6, AD-12, and AD-23. Existing Contracts remains the single provider-neutral authority, changes are additive for current providers/consumers, and test vectors define durable bytes without introducing a runtime engine or backend.

**UX coverage:** No direct UX requirement applies. Contract diagnostics and fixtures use bounded reason codes and synthetic data only; they expose no payload, credential, provider-private detail, or user-facing legal-policy copy.

**Dependencies:** Story 8.1's exact replacement normative digest `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`, detached approval `AR-20260913-01`, and explicit Story 8.2 authorization; completion/8.3 authorization is separately bound by `AR-20260914-01`. Current-source compatibility must be reverified before editing because the approved source baseline is historical.

**Current reconciliation (2026-10-05):** Story 8.2 is done under `AR-20260914-01`, which approves its exact reviewed additive contracts/frozen vectors and authorizes 8.3. The existing Contracts surface, fixture bytes, two-toolchain verifiers and approval/evidence packets remain unchanged. The provider-neutral non-packable core exists under in-progress 8.3; later successors remain gated. This reconciliation repins no proof or validator and grants no Dapr-amendment authority.

**Acceptance Criteria:**

**Given** Story 8.2 activation is requested
**When** its preflight runs against the working baseline
**Then** the Story 8.1 normative markers, LF/no-BOM rule, SHA-256, fixture references, `AR-20260913-01` identities/roles/disposition, and `story_8_2_authorized` state match exactly, while current EventStore public/source/package identities and preservation seams are recorded and compared with the approved baseline
**And** a digest mismatch, altered normative byte, missing approval, incompatible drift, unresolved ambiguity, or working-tree uncertainty blocks code and returns the affected decision to the ADR rather than selecting a default.

**Given** the existing Contracts security surface is inventoried
**When** additive API design is reviewed
**Then** every existing type/member, default-interface behavior, nullability, serialization shape, reason code, metadata bound, source/package consumer, fake/no-op provider, and compatibility test is mapped to retain, extend, or explicitly leave unchanged
**And** no existing provider/consumer is forced to implement new members, reference an engine/backend package, change current no-op behavior, reinterpret v1 metadata, or adopt a breaking binary/source/serialization contract.

**Given** the frozen Story 8.1 policy and erasure seams are implemented
**When** `src/Hexalith.EventStore.Contracts/Security` is inspected
**Then** one public type per file provides the exact approved `PersonalDataAttribute`, `PayloadProtectionPayloadKind`, `PersonalDataPolicyDecision`, `PersonalDataPolicyContext`, `IPersonalDataPolicy`, `PayloadErasureState` types, `IErasureStateProvider`, and selected stable v2 event/snapshot context, carrier, and completion contracts with documented ownership, bounds, nullability, cancellation, and typed outcomes
**And** the types contain no Azure/DAPR/Server/domain/UI dependency, legal-policy default, provider implementation detail, plaintext/key field, parallel lifecycle taxonomy, or unapproved reflection/discovery behavior.

**Given** `IEventPayloadProtectionService` lacks context required by the approved v2 contract
**When** it is extended
**Then** backward-compatible default overloads/adapters carry exact identity, payload kind, property path, key/version, and completion context while delegating safely for existing providers according to the frozen compatibility rule
**And** old implementations compile and run unchanged, unsupported v2 operations remain explicit typed outcomes, cancellation is preserved, and default methods never claim v2 protection, fabricate key identity, or silently drop authenticated context.

**Given** durable `pdenc-v2` fixture inputs are materialized
**When** the repository-owned vector manifest and files are generated/reviewed
**Then** every atomic field, UTF-8 byte sequence, path-manifest entry, 11-field AAD, key/nonce/plaintext/ciphertext/tag, envelope/wrapper, expected outcome, vector id, Story 8.1 section, and SHA-256 is explicit, bounded, synthetic, ordered, and immutable under a documented regeneration command
**And** fixtures contain no real tenant/payload/key/credential/provider identity, culture-dependent text, ambient randomness/time, hidden binary, or hand-edited derived value without a hash failure.

**Given** golden correctness is claimed
**When** two independent toolchains implement the frozen atomic inputs and encoding rules
**Then** both reproduce G-001, the NIST AES-256-GCM control, and every Story 8.2-assigned owner golden byte-for-byte—including path manifest, AAD, ciphertext/tag, envelope, wrapper, and hashes—and retained evidence records exact tool/runtime versions and commands
**And** shared generated code, one library called from two wrappers, copied expected output, author assertion, or comparison only after normalization does not count as independent reproduction.

**Given** malformed or hostile vectors are evaluated
**When** the Story 8.1 V001–V138 registry is traced
**Then** every vector maps to an owning story/test tier and Story 8.2 executes all contract/parser/encoding/API-assigned positive, negative, boundary, cross-scope substitution, path ambiguity, metadata mutation, unknown-version, oversized, cancellation, and no-leak cases with exact typed results
**And** unimplemented future engine/provider/persistence vectors remain visibly predecessor-gated rather than skipped, marked passing, weakened, or simulated as production proof.

**Given** contract serialization and diagnostic surfaces are tested
**When** types, fixtures, exceptions, test output, logs, and evidence render success or failure
**Then** durable names/values and reason codes match the frozen vocabulary, unknown fields/versions fail according to policy, equality/round-trip/bounds are deterministic, and output is constructively allowlisted
**And** no plaintext, raw protected bytes, DEK/KEK material, nonce/tag outside approved synthetic fixtures, provider URI/error, credential, unbounded metadata, or unsafe fixture value leaks into runtime-facing contracts or diagnostics.

**Given** source and package compatibility is validated
**When** Contracts restore/build/test and representative existing no-op/fake/custom providers compile against source and staged package outputs
**Then** current behavior remains unchanged unless the new overload is explicitly invoked, public API and serialization baselines show only approved additive differences, and dependency graphs remain provider-neutral
**And** a source-only green build, suppression, baseline overwrite without review, test fake updated to hide a breaking change, or package graph containing the future engine/adapter cannot satisfy compatibility.

**Given** Story 8.2 completion is requested
**When** digest/source preflight, public API inventory/diff, contract unit/property tests, fixture schema/hash validation, two-toolchain goldens, mutation/negative/no-leak corpus, existing-provider compatibility, and package-mode consumer checks pass
**Then** an immutable evidence packet binds exact source SHA, normative digest, contract/fixture inventory and hashes, commands/results, limitations, and named EventStore owner, Security Reviewer, and independent Test/Vector reviewer approvals
**And** Story 8.3 remains blocked until that exact evidence explicitly authorizes it; no core engine, production adapter, Server hook, packability/manifest change, Azure resource, Parties mutation, release, or G5 claim is created by Story 8.2.

### Story 8.3: pdenc-v2 Core Cryptographic Engine

As a platform security owner,
I want the provider-neutral `pdenc-v2` engine to implement the frozen vectors,
So that cryptographic behavior is shared without coupling to one key provider.

**Requirements coverage:** Primary ownership of FR37's provider-neutral cryptographic-core slice; supporting NFR1/NFR3 confidentiality and safe diagnostics plus NFR19 byte-stable, bounded, zeroing, and fail-closed implementation.

**Architecture constraints:** AD-12 and AD-23. The core implements only approved Story 8.1/8.2 contracts and bytes, owns mutable sensitive buffers it can actually zero, depends inward on Contracts, remains provider-neutral/non-packable, and cannot claim production conformance.

**UX coverage:** No direct UX requirement applies. All externally observable outcomes are typed, bounded, and support-safe; the core exposes no UI, payload preview, key detail, or provider-specific recovery copy.

**Dependencies:** Story 8.2 must be complete with an immutable evidence packet that matches the approved Story 8.1 digest and explicitly authorizes Story 8.3. No current ledger status or partial contract implementation substitutes for that gate.

**Current reconciliation (2026-10-05):** Story 8.3 remains in progress under `AR-20260914-01`, the frozen core specification and existing constructibility approvals. `Hexalith.EventStore.PayloadProtection` exists as a provider-neutral non-packable core. Its frozen intent/evidence, no-provider/no-Server boundary and tracker value are preserved byte-for-byte; the detached Dapr draft requires impact/reapproval review before any affected successor change and does not claim 8.3 completion.

**Acceptance Criteria:**

**Given** Story 8.3 activation is requested
**When** authorization preflight runs
**Then** it verifies the unchanged Story 8.1 normative digest, exact Story 8.2 source/contract/fixture hashes, independent golden results, compatibility evidence, approvals, and explicit Story 8.3 authorization
**And** stale/missing evidence, a changed fixture or contract, open security/vector finding, incompatible current-source drift, or authorization for another story blocks implementation and records the exact mismatch.

**Given** the core project is created
**When** solution and dependency graphs are inspected
**Then** `src/Hexalith.EventStore.PayloadProtection/Hexalith.EventStore.PayloadProtection.csproj` targets the approved framework, sets `IsPackable=false`, remains opt-in, references `Hexalith.EventStore.Contracts`, and uses only centrally governed provider-neutral/BCL/Microsoft.Extensions/DAPR dependencies allowed by the specification
**And** it contains no Azure SDK, domain assembly, Server implementation, UI/Admin, consumer, provider credential, production configuration, package-manifest entry, local package version, or automatic default registration.

**Given** a canonical property path and protection context are supplied
**When** path traversal and AAD encoding execute
**Then** eligible values, ordering, escaping, duplicate/ambiguous paths, depth/count/length bounds, payload kind, tenant/domain/aggregate/type/path/key-version/format fields, integer encoding, separators, and UTF-8 bytes match the Story 8.2 manifest and all assigned vectors exactly
**And** reflection order, dictionary order, culture, runtime type name drift, Unicode normalization assumptions, missing scope, wildcard ambiguity, duplicate selection, or caller-supplied alternate bytes cannot change authenticated identity silently.

**Given** a selected event property or snapshot value is protected
**When** the core engine runs
**Then** it uses the approved AES-256-GCM algorithm, CSPRNG-generated nonce of exact length, per-value key/nonce/AAD semantics, exact envelope encoding, authentication tag, format identifiers, and bounded output matching G-001 and every applicable Story 8.2 golden
**And** nonce reuse/deterministic nonce, unauthenticated metadata, alternate algorithm/tag length, partial output, plaintext fallback, ambient key source, or mutation of caller-owned input is forbidden.

**Given** an approved `pdenc-v2` envelope is unprotected
**When** strict parsing and authentication run
**Then** every field, version, algorithm, length, encoding, canonical order, duplicate/unknown member rule, context/AAD match, and trailing-data condition is validated before any plaintext is returned, with exact readable or typed unreadable outcome
**And** malformed, truncated, oversized, tampered, wrong-scope, wrong-key-version, unknown-version/algorithm, authentication-failed, or provider-opaque input never becomes partial plaintext, legacy input, redacted success, empty data, or a raw cryptographic exception.

**Given** protect/unprotect succeeds, fails, is cancelled, or throws internally
**When** engine-owned plaintext, DEK, AAD staging, decoded envelope, or temporary output buffers leave use
**Then** every mutable sensitive buffer owned by the engine is zeroed in deterministic `finally` paths, pooled buffers are cleared before return, and ownership/aliasing rules are documented and tested
**And** the engine never falsely claims it erased caller-owned CLR objects, immutable strings, JSON DOMs, aliased memory, provider buffers it does not own, or data already copied by a serializer/runtime.

**Given** input, output, path, collection, nesting, metadata, or work limits are reached
**When** validation or cryptography executes
**Then** fixed approved maxima are checked before allocation/work, cancellation is observed at the specified safe points, integer/size arithmetic is overflow-safe, and failures return the frozen bounded taxonomy without unbounded CPU/memory amplification
**And** cancellation after an irreversible boundary is not mislabeled, partially protected results are not returned, and retry/caller behavior cannot bypass the same bounds.

**Given** concurrent calls use the engine
**When** deterministic and stress tests run
**Then** immutable configuration/codecs are thread-safe, per-operation sensitive state is isolated, randomness is never shared incorrectly, failures cannot poison later operations, and deterministic injectable seams exist only under approved test boundaries
**And** global mutable nonce counters, cached plaintext/DEKs, cross-tenant context reuse, unsafe static buffers, or tests that replace production cryptography are prohibited.

**Given** logging, tracing, metrics, exceptions, and test/evidence output observe the core
**When** every success/failure/cancellation/vector path runs with the sentinel corpus
**Then** only allowlisted low-cardinality operation, format/version, payload-kind, result/reason, duration/count, and synthetic vector identifiers are emitted
**And** plaintext/ciphertext, keys, nonce/tag, full AAD/path, tenant/domain/aggregate/message identity, provider details, serialized envelope, exception parameters, or sentinel encodings never leave approved synthetic fixture artifacts.

**Given** core correctness is challenged
**When** unit/property/mutation/fuzz/boundary/concurrency/cancellation/zeroing/no-leak tests run
**Then** G-001, NIST control, every assigned V-vector, round-trip invariants, single-bit mutations of every authenticated region, cross-scope substitutions, parser corpus, maximum/over-limit cases, and deterministic failure taxonomy pass against Story 8.2 bytes
**And** self-round-trip alone, an unreviewed crypto wrapper, disabled mutation, skipped fuzz seed, mock algorithm, or only happy-path ciphertext comparison cannot establish correctness.

**Given** Story 8.3 completion is requested
**When** dependency/API scans, warnings-as-errors/AOT-relevant build checks, golden and mutation corpus, bounds/concurrency/cancellation, owned-buffer zeroing, no-leak scans, and source/package-preservation tests pass
**Then** an immutable evidence packet binds source SHA, Story 8.1 digest, Story 8.2 contract/fixture hashes, project/dependency inventory, commands/results, limitations, and named owner/security/test approvals
**And** only Stories 8.4 and 8.5 may be explicitly authorized from that evidence; the project stays non-packable and no Azure adapter, Server wiring, persisted v2 data, package/release, Parties mutation, or G5 claim exists.

### Story 8.4: Compatibility Readers And Mixed-History Routing

As a platform maintainer,
I want every approved historical format routed explicitly,
So that new protection never strands or silently downgrades durable history.

**Requirements coverage:** Primary ownership of FR37's historical/mixed-read compatibility slice; supporting NFR7 no-silent-loss, NFR12 compatibility, and NFR19 fail-closed typed read routing.

**Architecture constraints:** AD-6, AD-8, AD-12, and AD-23. Each durable record is classified independently from constructive metadata/format/shape evidence, protected content authenticates before use, and unreadable history stops dependent work rather than becoming plaintext or a skipped event.

**UX coverage:** No direct UX implementation applies. Public/Admin consumers receive only existing bounded readability decisions and safe reason codes; authorization does not permit ciphertext, plaintext-on-failure, key/provider detail, or hidden continuation past unreadable history.

**Dependencies:** Story 8.3 must be complete and its exact evidence must explicitly authorize Story 8.4. Story 8.5 may proceed in parallel after the same gate; neither story depends on the other's implementation.

**Current reconciliation:** Story 8.4 is backlog and dependency-blocked. Existing EventStore paths already use protection metadata and typed readability outcomes for aggregate rehydrate, publish, projection, replay, Admin, snapshots, and restore, but no shared `pdenc-v2` engine/router exists. Parties `json+pdenc-v1` evidence belongs to a separately sourced consumer and must remain behind exact legacy-reader registration rather than being reimplemented or assumed available here.

**Acceptance Criteria:**

**Given** Story 8.4 activation is requested
**When** predecessor preflight runs
**Then** the approved Story 8.1 digest, Story 8.2 contract/fixture hashes, Story 8.3 core project/API/vector/no-leak evidence, and explicit Story 8.4 authorization match the current source baseline
**And** missing authorization, core/vector drift, unresolved parser defect, changed historical contract, or failed preservation test blocks compatibility work rather than adding a permissive route.

**Given** an event or snapshot enters a read path
**When** compatibility routing begins
**Then** the router first parses the bounded `eventstore.protection` carrier, then classifies reserved serialization format and bounded wrapper/marker shape, verifies their agreement, and selects exactly one legacy-unprotected, redacted, registered-v1, shared-v2, or opaque/mismatch route per record
**And** route selection does not inherit from the first/latest stream record, file extension, CLR type, tenant configuration, caller hint, provider exception text, or best-effort content sniffing.

**Given** metadata is missing or exactly unprotected
**When** ordinary `json` or a non-reserved historical custom format has valid bounded bytes and no protected marker/wrapper
**Then** bytes pass through unchanged with explicit legacy/unprotected classification, preserving original format and order
**And** this compatibility path never proves the data was non-sensitive, accepts a reserved `json+pdenc-*` prefix as custom plaintext, or overrides a detectable protected shape/mismatch.

**Given** exact `json-redacted` bytes contain no encrypted marker
**When** the redacted route executes
**Then** valid bounded redacted JSON passes through unchanged with redacted state and remains eligible only for operations that accept redacted evidence
**And** it is not decrypted, re-protected automatically, represented as original/recoverable plaintext, or accepted when metadata/shape claims protected content.

**Given** exact `json+pdenc-v1` and bounded `$enc` shape are present with approved v1 or compatible missing legacy metadata
**When** routing occurs
**Then** the exact configured legacy reader id—`parties-pdenc-v1` for the approved consumer evidence—owns readable/typed-unreadable behavior through a bounded registration seam
**And** the shared engine does not reinterpret v1 cryptography, depend on Parties, synthesize that reader, or treat a missing/wrong reader as plaintext; absence returns `ProviderOpaqueUnsupportedOperation`.

**Given** exact approved v2 metadata, `json+pdenc-v2`, and valid `$pdenc` wrapper shape agree
**When** routing occurs
**Then** each wrapper is bounded/parses canonically, key/lifecycle resolution is requested through the approved seams, Story 8.3 authenticates exact context/AAD before JSON replacement, and only fully readable output receives unprotected read metadata
**And** partial plaintext, unauthenticated JSON parse/use, path replacement before all required checks, unknown extra wrappers, or one successful field hiding another unreadable field is forbidden.

**Given** metadata, format, wrapper, version, or shape disagree
**When** classification runs
**Then** exact v1/v2/redacted/legacy mismatch cases map constructively to `BytesMetadataMismatch`, `MalformedMetadata`, `UnknownMetadataVersion`, `ProviderOpaqueUnsupportedOperation`, or the existing semantically exact typed reason without calling a provider unnecessarily
**And** malformed/truncated/oversized/non-canonical envelopes, unknown reserved versions, forbidden carrier fields, or authentication failure do not fall through to another reader, expose parser/provider text, or return empty/default data.

**Given** a stream contains legacy, redacted, v1, and v2 records in any order
**When** aggregate replay, publication, live/retry/rebuild projection, stream/replay API, Admin decoding, or export reads it
**Then** every record follows its own route in sequence and processing stops at the first unreadable sequence with one canonical bounded decision correlated to safe stream/sequence identity
**And** no later event is parsed/applied/published/projected/exported, no checkpoint or read model advances, no partial aggregate/result is returned, and retrying does not change the classification without changed authoritative evidence.

**Given** a stored snapshot is legacy, redacted, v1, v2, mismatched, unknown, malformed, opaque, or unreadable
**When** snapshot load executes
**Then** legacy state passes only under the approved matrix, v1 uses the registered legacy snapshot reader, v2 validates exact registered type/alias/`JsonTypeInfo` and snapshot AAD before deserialization, and every protected unreadable snapshot records the canonical decision, remains stored, and returns no snapshot so event replay may continue or fail closed
**And** only corrupt unprotected legacy snapshots may use the existing deletion exception; protected/opaque snapshots are never deleted, treated as cache misses without evidence, deserialized before authentication, or replaced by plaintext fallback.

**Given** deployment moves through dual-read/read-only/V2-write or rollback modes later
**When** compatibility capability is declared
**Then** the router exposes exact supported reader ids/formats/versions and preserves legacy/v1/redacted/v2 readers independently of current write mode, highest-written watermark, or elapsed time
**And** this story enables no v2 production write, rewrites/re-encrypts no immutable event, removes no legacy reader/fixture, and cannot make a v1-only/no-op binary safe after a v2 watermark.

**Given** diagnostics and evidence observe routing
**When** the complete matrix and sentinel corpus execute
**Then** only route id, format/version, safe payload kind, bounded reason, safe sequence correlation, and outcome counts are emitted with deterministic classification
**And** plaintext/ciphertext, envelope bytes, metadata bodies, paths/AAD, key aliases/versions beyond approved internal correlation, provider URI/request/error, tenant data, or later unread events never appear in logs, metrics, traces, ProblemDetails, Admin, or evidence.

**Given** Story 8.4 completion is requested
**When** exhaustive metadata-format-shape table tests, legacy/custom/redacted/v1 registration/v2 vectors, mixed-history permutations, first-unreadable stop/checkpoint assertions, snapshot retention/fallback, cancellation, fuzz/bounds, and no-leak tests run across each existing EventStore read path seam
**Then** an immutable packet binds source SHA, normative/contract/core evidence, route matrix, reader registry, fixture hashes, commands/results, limitations, and owner/security/test approvals
**And** it satisfies only the compatibility half of Story 8.6's gate; no Azure adapter, lifecycle store, Server persistence integration, packability/release, Parties edit, legacy-path deletion, or G5 claim is authorized.

### Story 8.5: Policy And Key-Lifecycle Mechanics

As a platform security owner,
I want domain-neutral policy and key lifecycle behind stable contracts,
So that domains retain legal policy while reusable mechanics remain consistent.

**Requirements coverage:** Primary ownership of FR37's policy-discovery, wrapped-key state, lifecycle/cache/resilience/audit slice; supporting NFR1–NFR4, NFR7, and NFR19 fail-closed confidentiality, isolation, operability, and no-silent-loss behavior.

**Architecture constraints:** AD-1, AD-10, AD-12, and AD-23. Domain policy selects values only, provider-neutral mechanics use exact tenant-scoped DAPR state contracts and current authorization/lifecycle evidence, and no cache, retry, infrastructure scope, or operator action can bypass irreversible state.

**UX coverage:** No direct UX implementation applies. Lifecycle/audit/telemetry outputs are bounded operational contracts only; Parties retains legal-policy, erasure-orchestration, certificate/report, and user-facing UX/copy ownership.

**Dependencies:** Story 8.3 must be complete and explicitly authorize Story 8.5. Story 8.4 may proceed in parallel, but Story 8.6 requires approved completion evidence from both 8.4 and 8.5.

**Current reconciliation:** Story 8.5 is backlog and dependency-blocked. Existing Contracts include crypto-shredding/readability/restore workflows, while no shared policy discovery, wrapped-DEK store/index, lifecycle/fence/deployment/lease/operation/reconciliation schema, cache, backend SPI, or payload-protection resilience worker exists. The future engine project remains non-packable, and no provider/IaC resource is authorized here.

**Acceptance Criteria:**

**Given** Story 8.5 activation is requested
**When** predecessor preflight runs
**Then** it verifies the approved normative digest, Story 8.2 contract/fixture identities, Story 8.3 core/API/vector evidence, current state-store contracts, and explicit Story 8.5 authorization
**And** any drift in policy contracts, cryptographic context, state capabilities, key schema, or approval blocks implementation rather than being hidden behind an adapter/default.

**Given** attribute and explicit policy registrations exist
**When** personal-data selection runs over the single source-generated JSON serialization
**Then** the built-in attribute policy and registered `IPersonalDataPolicy`/`ICanonicalPersonalDataPathPolicy` instances use the exact identity/version/order rules, deterministic precedence, monotonic `Protect`/`Abstain` semantics, canonical pointer validation, subtree suppression, null handling, and selected-value bounds
**And** duplicate/invalid policy ids, custom-converter ambiguity without a canonical path policy, pointer/value mismatch, policy/getter exception, conflicting ancestor/descendant selection, undefined decision, or cancellation fails before key creation with no plaintext fallback or domain-name heuristic.

**Given** a domain is protected or unprotected
**When** erasure-state provider ownership is validated
**Then** each protected domain has exactly one keyed `IErasureStateProvider`, each unprotected domain has none, state/epoch is checked before reservation and every unprotect, and `Active`, `Pending`, `Invalidating`, `Invalidated`, `Deleted`, `Unknown`, `Unavailable`, and `Denied` follow the frozen read/write matrix
**And** wildcard/default/duplicate/missing provider ownership, regressed/unchanged transition epoch, exception-text parsing, or a cache/config value cannot synthesize an allowed state.

**Given** the provider-neutral key hierarchy is used
**When** a protected occurrence is reserved
**Then** the engine creates a fresh owned 32-byte DEK, canonical uppercase ULID `keyRef`, positive `dekVersion`, stable operation identity, exact scope/tenant-domain digests, and opaque backend wrap request while keeping provider root/KEK custody outside EventStore
**And** KEK version is never confused with DEK version, fingerprints never become lookup/authorization/uniqueness inputs, and raw keys/credentials/provider ids do not enter envelopes, public metadata, metrics, errors, certificates, or logs.

**Given** `KeyStateStoreName` is configured
**When** PF-02 capability preflight and schema validation run
**Then** the exact selected DAPR component proves strong reads, ETags, multi-operation transactions, compare-only/no-op CAS behavior where needed, and TTL for leases before readiness; all approved wrapped-key, scope/KEK index, lifecycle, fence, deployment, capability/completion/read lease, operation, reconciliation, and audit keys/closed schema-v1 values use the frozen grammar/bounds/order/canonical encodings
**And** query-all/prefix scans, unbounded maps/pages, unknown/duplicate/null fields, weak/eventual-only state, unsupported transaction semantics, local key grammar, ETags in values/logs, or capability inference from component type cannot satisfy the contract.

**Given** a v2 protect operation starts
**When** lifecycle, fence, deployment generation, and capability evidence permit writing
**Then** the engine strong-reads/CAS-binds unchanged authority, wraps the DEK, transactionally creates the `Reserved` wrapped record plus both complete index entries and operation marker, advances the irreversible format watermark when required, and only then returns distinct encrypted bytes and acquires the completion lease for the later persistence hook
**And** a payload never precedes its key record, a write cannot use stale/ambiguous authority, returned bytes cannot alias caller input, partial state cannot produce plaintext/no-op output, and this story does not itself persist an event or activate a reservation.

**Given** wrapping or state creation fails before payload persistence
**When** the operation is retried or reconciled
**Then** stable operation id and durable phase distinguish no-record, reserved, payload-returned, ambiguous, failed, and terminal outcomes; orphan candidates are retained/quarantined under the 24-hour and lease rules and wrap/state ambiguity is reconciled before another mutation
**And** reserved records are never automatically deleted without a future approved complete reverse-reference index proving zero event and snapshot references; scans or missing current data are insufficient.

**Given** KEK rotation, wrapped-record invalidation/deletion, restore, or break-glass is requested
**When** lifecycle mechanics execute
**Then** complete bidirectional scope/KEK indexes and ETags prove membership, rewrap uses the recorded old and selected new provider versions through `RewrapPending`, lifecycle becomes `Invalidating` with a greater epoch before read/write denial, leases/caches drain before irreversible completion, restore never lowers epochs/watermarks, and every ambiguous mutation reconciles by stable operation id
**And** immutable events are not re-encrypted/re-written, provider KEK deletion is not inferred from record deletion, old KEK use is not retired early, break-glass cannot reverse terminal state/bypass authentication, and story completion is not deletion proof.

**Given** an unprotect operation may use a DEK cache
**When** lookup, unwrap, hit, expiry, eviction, invalidation, replacement, cancellation, or shutdown occurs
**Then** a strong current lifecycle/erasure read and distributed read lease precede cache access; the exact scoped cache key, 1,024-entry/60-second defaults and hard 4,096-entry/five-minute maxima apply; single-flight unwrap isolates waiter cancellation; and every owned array is copied/zeroed on all disposal paths
**And** there is no sliding, disk, distributed-plaintext, payload, cross-tenant, failure, denied, missing, invalidated, cancelled, or partially built cache entry, and pub/sub acknowledgement is acceleration rather than correctness authority.

**Given** state/backend operations encounter transient or permanent failures
**When** resilience applies
**Then** eligible strong-read/wrap/unwrap transients use at most three total attempts inside 10 seconds with approved delays/jitter/Retry-After bound; caller cancellation and permanent/auth/not-found/malformed/crypto failures do not retry; ambiguous mutations reconcile first; and the backend-scoped circuit breaker follows the frozen threshold/half-open/backoff rules
**And** retry layering cannot exceed the effective bound, choose another backend, repeat a non-idempotent mutation blindly, cache failure, parse provider text, or fall back to plaintext/no-op.

**Given** policy/lifecycle/cache/reconciliation emits observability or audit
**When** sentinel and cardinality checks run
**Then** exact approved activity/meter/instrument names and closed low-cardinality tags are used, and audit records contain only the approved identifiers, scope allowed by audit policy, states/epochs, fingerprints, operation/result/reason, actor, attempt/duration, and UTC time
**And** tenant/resource/keyRef/provider version/URI, state-store key/ETag, operation identity in metric tags, credential, payload/protected bytes, nonce/tag/wrapped key, exception/stack, certificate/report body, or arbitrary extension is emitted.

**Given** Story 8.5 completion is requested
**When** policy ordering/ambiguity, state-schema/canonicalization, real DAPR PF-02 capabilities, transaction/fence/reservation faults, lifecycle/rotation/invalidation/restore, cache/lease/single-flight/zeroing, retry/breaker/cancellation, reconciliation, audit/telemetry, and no-leak suites run
**Then** an immutable packet binds source SHA, normative/core evidence, component identity/capabilities, schema and policy inventories, fault commands/results, limitations, and owner/security/operations/test approvals
**And** it satisfies only the lifecycle half of Story 8.6's gate; no Azure adapter/resource, Server event/snapshot wiring, package/release transition, Parties mutation, provider-key deletion, or G5 claim is authorized.

### Story 8.6: Azure Key Vault Production Adapter Conformance

As an operations and security owner,
I want one real production adapter to conform through qualified Dapr key operations without transferring custody,
So that provider-neutral engine claims are proven against an operated service.

**Requirements coverage:** Primary ownership of FR37’s production-backend adapter/conformance slice; supporting NFR1/NFR3/NFR4, NFR17, NFR19 and PRD §8.4. Existing confidentiality, no-leak, compatibility, custody and rollback criteria remain mandatory.

**Architecture constraints:** AD-1, AD-9, AD-11–AD-13, AD-23. Qualify the pinned Dapr runtime/client/API and `crypto.azure.keyvault` candidate before choosing provider dependencies. The frozen §§5/11/16 and PF-01 currently prescribe a direct Azure adapter; the [detached Dapr amendment](../implementation-artifacts/spec-shared-payload-protection-dapr-amendment-2026-10-05.md) is draft/unapproved and must pass exact-content review before affected implementation. Policy approval does not rewrite frozen bytes or authorize provider SDKs/exceptions.

**UX coverage:** No UI change. Readiness/metrics/audit/outcomes expose bounded safe backend/profile/version fingerprints and reason codes, never vault/key URIs, credentials, provider bodies, key material or payloads.

**Dependencies:** Both approved 8.4 and 8.5 packets must match 8.3/8.2/8.1 and explicitly authorize 8.6; the affected Dapr amendment/design and story/evidence reapproval gates must close. Azure resource/identity/network/fault-injection/cleanup additionally needs named Security/Operations/IaC authority. Inventory disposition coordinates with 3.17 without creating a prerequisite cycle.

**Current reconciliation:** Backlog and dependency-blocked; adapter absent, Dapr key-operation suitability unknown, no provider SDK/API/package selected, no conforming live Azure environment proven. The frozen Premium/RSA-HSM custody and pdenc-v2/AAD remain authority. Retain historical SDK-selection decisions as evidence for their original approved bytes; they cannot bypass PRD §8.4 or approve this amendment.

**Acceptance Criteria:**

**Given** qualification/activation is requested
**When** source, normative digest, predecessors, amended-design approvals and external authority are verified
**Then** the exact approved identities, mutation scope, custody/cleanup/retention plan and resource receipt are recorded
**And** missing/stale/mismatched approval, production data/key reuse or ambiguous service authority blocks implementation/provisioning evidence.

**Given** production key operations are required
**When** the pinned Dapr runtime, client/HTTP/gRPC API and crypto component are qualified
**Then** exact-version wrap/unwrap, strong current-version discovery, RSA-HSM-3072/non-exportability/operation validation, RSA-OAEP-256, deterministic identity/least privilege/private connectivity, cancellation, combined retry budgets, constructive typed failures, custody/buffer ownership/zeroing, historical decryptability and rollback have per-operation exact-profile evidence
**And** component existence, an encrypt/decrypt happy path, a missing SDK convenience method or a Dapr secret store is insufficient; unknown rows remain unresolved and unsupported operations return to Architecture/Security for a compatible design, separately reviewed format migration or isolated evidence-backed exception.

**Given** a qualified and approved Dapr design
**When** the companion adapter and options contract are implemented
**Then** supported provider operations traverse Dapr, application options use logical component/key identities, deployment owns endpoint/authentication/scopes/identity, dependencies are centrally governed and `IsPackable=false` remains
**And** only a documented separately accepted unsupported operation may retain provider-specific application options/dependencies in exact isolated paths; no direct Azure SDK is selected from the old story prescription, no release manifest changes, Contracts/core duplication or automatic enablement occurs. Package identity/count changes remain 8.8’s atomic concern.

**Given** the component/provider identity and startup contract are validated
**When** readiness probes run
**Then** closed options/TLS and deterministic system- or selected user-assigned identity meet the approved environment/ambiguity rules; an enabled time-valid provider-generated non-exportable RSA-HSM-3072 current version has exactly wrap/unwrap operations and matching identity, and a fresh 32-byte RSA-OAEP-256 wrap/unwrap probe is compared in fixed time and zeroed with state/lifecycle capabilities checked
**And** missing/ambiguous identity, ambient/developer/credential fallback outside approved Development, key administration/export/secret/certificate access, malformed profile, probe mismatch or unsupported Dapr metadata/operation guarantees fail closed or return to review. A probe grants no key creation/rotation or production conformance.

**Given** new wraps, historical unwraps or provider failures occur
**When** exact versions, freshness, cancellation, retry/breaker and reconciliation behavior are observed through Dapr
**Then** new wraps use the strongly validated current version, historical unwrap uses the recorded exact version, refresh failure blocks stale new wraps, identity/algorithm/length and owned buffers are checked, and structured conditions preserve denied/unavailable/missing/deleted/consistency/cancellation mappings
**And** no current-version fallback, local RSA, algorithm/key downgrade, message-text inference, permanent-failure retry, nested retry multiplication, deletion inference without lifecycle proof, blind ambiguous replay or direct-provider fallback occurs.

**Given** a separately authorized isolated real-service environment
**When** custody and conformance are tested
**Then** ordinary Premium vault, RSA-HSM-3072 KEK, 90-day immutable soft-delete/purge protection, private endpoint/DNS, disabled public access/trusted-service bypass, diagnostic sink, key-scoped least-privilege runtime identity and distinct provisioning identity satisfy the unchanged profile, with qualified Dapr app/component scopes and authentication
**And** software key, Managed-HSM substitution, public endpoint, broad/admin identity, production data/key, Dapr secret store, emulator/LocalDevelopment or mock cannot satisfy the gate.

**Given** real persisted wrapped-key/v2 event/snapshot history
**When** wrap/persist/restart/read, rotation/rewrap, identity/service denials, exact-version 404/disabled/expired keys, throttling/Retry-After, timeouts/network/5xx/TLS failure, cancellation/breaker, ambiguous mutation, stale-cache invalidation and post-v2 rollback prerequisites execute
**Then** logical Dapr state/actor readback, exact typed outcomes, key/version/profile and custody evidence, no-leak/zeroing, redacted environment identities, runtime/client/component/provider API/package versions, UTC interval, commands/results and limitations are retained
**And** mocks prove classifier logic only; notification/status/configuration or one state row cannot establish conformance or cross-component transaction guarantees.

**Given** deletion/erasure/backup/rollback is assessed
**When** evidence is reviewed
**Then** online wrapped-DEK invalidation is distinguished from destruction/expiry of all recoverable replicas/exports/backups/restore/DR copies, old KEK versions/key records and historical readers are retained, and unknown copies stay pending/operator-required
**And** recoverable KEK deletion, primary-row/cache invalidation or provider audit never certifies full immediate per-subject erasure.

**Given** completion is requested
**When** operation qualification, approved design/profile, live Dapr custody/failure/persistence/compatibility/no-leak/rollback and dependency/API checks pass
**Then** an immutable packet binds exact amended/base and predecessor identities, Dapr/component/provider/source/package evidence, authority, commands/results, cleanup/retention/limits and named Architecture/Security/Operations/EventStore/Release/Test approvals
**And** only 8.7 may be explicitly authorized; no Server enablement, external release, production traffic, Parties migration, unauthorized key/resource mutation or G5 closure follows. This planning reconciliation leaves 8.6 backlog and qualification unresolved.

### Story 8.7: Server Persistence And Snapshot Integration

As an EventStore operator,
I want the approved engine integrated into event and snapshot persistence,
So that protection is opt-in, tenant-safe, durable, and reversible without private serialization paths.

**Requirements coverage:** Primary ownership of FR37's EventStore Server persistence/read integration slice; supporting NFR1–NFR2 confidentiality/isolation, NFR7 no-silent-loss, NFR16 persisted production-path evidence, and NFR19 fail-closed startup/read/write behavior.

**Architecture constraints:** AD-5, AD-6, AD-8, AD-10, AD-12, and AD-23. `AggregateActor` remains sole append coordinator, all event protection completes before staging, occurrence identity comes from trusted persistence context, read routes share one typed compatibility boundary, and existing no-op/default behavior remains valid until explicit registration.

**UX coverage:** No primary UX implementation. Streams/Admin endpoints and diagnostics retain authorization plus support-safe bounded readability outcomes; they never expose protected/plaintext-on-failure data, key/provider detail, or a false completion/readiness state.

**Dependencies (approved successor planning, 2026-11-08):** Completed Story 8.12 with the approved Dapr/Kubernetes software-key and wrapped-record profile, real Kubernetes/gRPC conformance, the accepted latest-runtime input from 3.21/Builds, completed index-capacity/erasure-memory work, compatible 8.1–8.5 evidence, and current shared-state/fleet/fence/restore admission. The [approved course correction](sprint-change-proposal-2026-11-08.md) replaces the custom RSA/OpenBao binding prerequisite for this selected path. Azure 8.6 remains incomplete/deferred. The earlier [OpenBao supplement](../implementation-artifacts/spec-8-7-on-premises-backend-amendment.md) and authority `835f96ca5b4253f0598712a40773df468f02bd48f518eb0313794addfdc9b180` remain historical first-phase authority; they do not approve the new key-record/profile bytes. Story 8.12 must bind its separately approved successor authority before affected implementation.

**Current reconciliation (2026-11-08):** In progress. The neutral bounded wire contracts, binding backend, explicit authority profiles and closed registration/options validation from the first phase are retained with their original tests. Disabled preserves Server's concrete no-op; Enabled still refuses before hosted services. The approved revised intent consumes 8.12 and then integrates through existing actor hooks, preserving trusted occurrences, atomic append, reservation/completion and every typed read path. The frozen predecessor block and original baseline in the owning spec remain intact; no unseen schema, authority transition or Server activation is approved by planning.

**Acceptance Criteria:**

**Given** Story 8.7 activation is requested
**When** predecessor and environment preflight runs
**Then** Story 8.1 digest, Story 8.2–8.5 source/evidence hashes, the approved supplement and effective authority, selected real-backend profile/conformance, completed capacity prerequisites, state capabilities, current Server-hook inventory, authorization receipt, and permitted environment scope all match before host wiring; neutral EventStore contract/backend implementation may proceed independently
**And** stale/missing evidence, an incompatible Server path, unapproved provider access, incomplete 8.4/8.5 behavior, or unresolved persistence atomicity ambiguity blocks integration.

**Given** payload protection registration is omitted or configured `Mode=Disabled`
**When** any supported environment starts
**Then** Server retains exactly one concrete `NoOpEventPayloadProtectionService`, current serialization/persistence/read behavior and package dependencies remain unchanged, no backend/policy/state/provider is contacted, and stale backend configuration produces only the approved safe informational event
**And** package/assembly presence, policy registration, provider options, Key Vault endpoint, dependency injection order, or previous deployment state cannot enable protection or create readiness/protection claims.

**Given** `AddEventStorePayloadProtection` is called
**When** closed top-level options and environment mode are validated
**Then** exact `Mode`, `Backend`, `WriteMode`, `LegacyWriterId`, value/cache/operation bounds and approved environment/write-mode matrix apply, including the Dapr/Kubernetes selection and key-record reader capability defined by the approved 8.12 supplement; explicit valid Enabled registration replaces the no-op with exactly one engine descriptor only after all startup validators and prerequisite gates succeed; the existing first phase deliberately refuses every Enabled registration before host startup
**And** missing/unknown fields, multiple services, registration-order selection, non-exact Development, LocalDevelopment outside Development, absent adapter/legacy writer, unsupported mode, or failed backend/state/fence probe fails startup before traffic with no downgrade.

**Given** a root contains successor wrapped-key records or its authority generation changes
**When** startup, fleet admission or rollback eligibility is evaluated
**Then** every admitted reader supports the exact written key-record schemas and historical key versions under the approved successor authority
**And** event V2 support alone, a prior profile approval, silent root conversion or an older key-record reader cannot authorize that generation.

**Given** a typed command produces one or more events
**When** `EventPersister` serializes and protects them
**Then** trusted aggregate identity, persisted event type, aggregate-local sequence, payload kind, and current storage position context produce the exact Story 8.2 occurrence contract; every selected event is fully protected and has a durable `Reserved` key record/fence before any event/global-position state is staged, and only after all protection succeeds does the actor-owned atomic event save proceed
**And** caller extensions cannot supply/override AAD identity, a later global position is not guessed, one failed event cannot leave other events staged, input/result aliasing fails, plaintext fallback is forbidden, and domain processors/policies never write EventStore state.

**Given** actor event persistence succeeds, fails, is cancelled, or the process crashes around the boundary
**When** reservation completion executes or recovers
**Then** the exact completion lease/hook conditionally moves each referenced record `Reserved` to `Active` after confirmed durable save, releases leases, preserves stable operation identity, and schedules bounded reconciliation when a committed event references Reserved or completion is ambiguous
**And** a key record never follows its payload, persistence response alone cannot activate the wrong record, repeated completion is idempotent, no committed event is deleted/re-written, and unreferenced uncertainty is retained/quarantined rather than automatically deleted.

**Given** snapshot creation is due
**When** the approved engine protects it
**Then** the exact registered stable snapshot type id/alias and source-generated `JsonTypeInfo`, snapshot sequence, one-root manifest, v2 carrier, reservation/completion lifecycle, and provider/state rules are used; successful protected snapshots persist atomically under existing snapshot semantics
**And** protection failure remains advisory only when no plaintext/partial protected snapshot was staged and event save can complete independently, `throwOnFailure=true` still propagates, no plaintext snapshot fallback occurs, and a snapshot never proves event-history migration.

**Given** a stored protected, opaque, malformed, or unreadable snapshot is loaded or inspected
**When** snapshot routing executes
**Then** Story 8.4 authenticates/routes before deserialization, canonical readability evidence is recorded, unreadable protected state remains stored, and event replay begins only from a safe baseline or fails closed at its first unreadable event
**And** protected snapshots are not deleted as corrupt cache, exposed through Admin/manual inspection, accepted under an unknown CLR type, or used to skip lifecycle/erasure/provider checks.

**Given** aggregate rehydrate, publication/recovery, live/retry/rebuild projection, stream/replay API, Admin timeline/state, export, or restore reads durable events
**When** mixed-history routing runs
**Then** every path delegates to the same Story 8.4 typed reader with trusted occurrence context and current Story 8.5 lifecycle/backend evidence, stops at first unreadable sequence, preserves cancellation, and maps only bounded existing public/Admin outcomes
**And** no path privately parses/decrypts, publishes protected/partial plaintext, advances a projection/checkpoint, continues later events, exposes cross-tenant data, or normalizes provider/consistency failure into not-found/empty.

**Given** enabled mode starts or fleet authorization changes
**When** readiness and per-write admission are evaluated
**Then** exact spec/source/package-set/backend/read-format/write-mode capability leases, deployment generation, approval epoch/id, `ApprovedWriteMode`, `HighestWrittenFormat`/epoch, lifecycle, and provider/state readiness match; lease renewal loss makes readiness false and rejects traffic at the frozen bounds, and each protect rechecks authority before reservation
**And** static deployment inventory, startup-only check, stale lease/cache, operator config without durable fence, older/newer/ambiguous generation, or a v1-only reader in an open v2 generation cannot authorize a write.

**Given** `ReadOnly`, `CompatibilityLegacy`, or `RollbackLegacy` is configured
**When** protect/read operations execute
**Then** ReadOnly rejects every new protected/plaintext write while retaining approved readers; CompatibilityLegacy is allowed only before the v2 watermark with its exact writer; RollbackLegacy requires post-v2 approval, live v2 reader/backend, exact legacy writer, greater epoch, and retained watermark
**And** Enabled failure never falls to no-op/plaintext/LocalDevelopment/different provider/current key, `HighestWrittenFormat=V2` never decreases, and a v1-only/no-op binary refuses startup/traffic after v2 evidence.

**Given** provider/state becomes denied, missing/deleted, unavailable, stale, malformed, or ambiguous at runtime
**When** a write or read crosses the integration boundary
**Then** the approved typed outcome/retry/reconciliation behavior is preserved, readiness/traffic consequences are correct, current authorization and tenant scope still apply, owned buffers are zeroed, and durable state proves whether no write, reserved-only, committed, pending reconciliation, or unreadable occurred
**And** status/exception/log alone cannot claim persistence, protection, erasure, publication, projection, recovery, or rollback success.

**Given** current behavior and compatibility are validated
**When** source/package modes run without explicit engine registration and with each valid/invalid registration matrix
**Then** all existing providers/fakes/metadata/legacy histories compile and behave unchanged in default mode, Enabled modes remain additive, warnings-as-errors/public API guards pass, and no Phase 4 MVP host/consumer requires the future packages or credentials
**And** tests cannot globally replace the no-op, inject fake Azure as production proof, bypass DAPR/state/actor boundaries, or weaken existing protection/readability assertions to accommodate v2.

**Given** Story 8.7 completion is requested
**When** mode/startup matrices, event multi-write/cancellation/crash faults, reservation/completion/restart/reconciliation, snapshot create/load/fallback, every mixed-history Server path, tenant/authorization denials, fleet/fence/watermark changes, provider outages, restore admission, no-op preservation, and real persisted v2 evidence against the qualified on-premises backend run
**Then** an immutable packet binds source/spec/predecessor identities, topology/configuration, exact stored event/snapshot/key/fence/checkpoint/audit/provider evidence, commands/results, limitations, and named EventStore/Security/Operations/Test approvals
**And** only Story 8.8 may be explicitly authorized; both new projects remain non-packable, the manifest remains 14, and no external release, production enablement, Parties mutation, rollback deletion, or G5 claim occurs.

### Story 8.8: Package And Release Integration

As an EventStore release owner,
I want the approved Dapr-path engine released through one governed package-set transition,
So that optional security capability is reproducible and cannot partially publish.

**Requirements coverage:** Primary ownership of FR37's package/release-provenance slice; supporting NFR9–NFR11 build/release determinism, isolation, and completeness plus NFR16 package-only evidence.

**Architecture constraints:** AD-11, AD-12, and AD-23. `tools/release-packages.json` is the sole release inventory, the selected engine addition and full manifest transition atomically under one version/provenance chain; the retained Azure companion remains non-packable; dependency versions remain centralized, and external publication requires separate durable authority.

**UX coverage:** No direct UX requirement applies. Package documentation describes configuration and proven operational states without moving Parties UX/copy or representing package installation as protection/readiness/G5.

**Dependencies:** Stories 8.12 and 8.7 must be complete with exact persisted Server/Dapr/Kubernetes evidence and explicit authorization for Story 8.8. Registry publication, release-environment use, signing/attestation, and any externally visible tag/package mutation additionally require the release owner's separately bound authority.

**Approved on-premises release scope (2026-11-08):** [Course correction P6](sprint-change-proposal-2026-11-08.md) replaces mandatory engine/Azure pair publication for the selected Dapr/Kubernetes path. Story 8.8's exact release spec must qualify an atomic 14-to-15 transition adding only `Hexalith.EventStore.PayloadProtection`, using the built-in backend and existing Dapr dependency. The Azure companion remains non-packable/deferred; its eventual addition requires separate Azure conformance and release approval. No third Dapr adapter package is created.

**Current reconciliation (2026-11-08):** Backlog and dependency-blocked. Both future projects exist and remain non-packable, while `tools/release-packages.json` still lists 14 packages. Existing guards retain that current count until the separately implemented 8.8 transition. No future engine package, real packaged Kubernetes path or release proof exists; planning does not change package bytes, versions or inventory.

**Acceptance Criteria:**

**Given** Story 8.8 activation is requested
**When** predecessor and release-authority preflight runs
**Then** it verifies the Story 8.1 digest, compatible Story 8.2–8.5, 8.12 and 8.7 evidence chain, exact source/working-tree baseline, current 14-package manifest hash, selected central dependencies, release tooling identity, and explicit Story 8.8 authorization; any planned external mutation additionally binds its destination/version/commit/workflow credentials and owner receipt
**And** missing/stale evidence, uncommitted package inputs, an absent required engine project, a failed real-backend/Server path, version ambiguity, or generic story approval blocks the package transition/publication respectively.

**Given** the approved engine project and Dapr/Kubernetes conformance are ready
**When** the atomic inventory change is applied
**Then** `Hexalith.EventStore.PayloadProtection` sets `IsPackable=true`, remains correctly included in `Hexalith.EventStore.slnx`, and is added exactly once to `tools/release-packages.json` with canonical id/path so the manifest changes directly from 14 to exactly 15
**And** the Azure companion remains `IsPackable=false` and outside the manifest; an extra adapter package, duplicate/renamed id, stale path, unqualified backend or inconsistent package set fails repository validation.

**Given** package and dependency metadata are inspected
**When** the engine and manifest-governed set pack
**Then** IDs, common semantic version, descriptions, license/repository/readme/icon/source-link/symbol settings, target framework, nullable/AOT/trimming declarations where applicable, and inward dependency graph match approved contracts; all Azure/Microsoft/Hexalith versions remain in the central catalog and `.csproj` references are versionless
**And** no Server implementation, domain/Parties/UI assembly, development secret/configuration, local source path, project-reference artifact, preview/unapproved dependency, credential, test vault identity, or transitive adapter dependency leaks into the provider-neutral package.

**Given** every manifest package is built and packed from the exact source revision
**When** manifest-driven pack and validation tools run
**Then** expected `.nupkg`/`.snupkg` files exist exactly once at one version, archive paths/metadata/dependencies are canonical, symbols/source link map to the source SHA, package contents match allowlists, and raw-byte SHA-256 values are recorded for all 15 packages
**And** missing/extra/renamed/duplicate/mixed-version archives, local/project metadata, unsafe archive traversal, untracked generated bytes, warning, non-deterministic rebuild, or package hash mismatch fails the entire set.

**Given** release inventory authorities and documentation are scanned
**When** the manifest count and package list change
**Then** release workflow inputs, validators, governance tests, solution/project inventory, CI/package commands, central-version guidance, architecture/brownfield/reference/upgrade documentation, generated inventory/readme, and release notes all derive from or agree with the 15-package manifest
**And** no stale “14 packages,” hard-coded expected count, manual list, consumer-local version authority, or assistant entry point (`AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md`) is edited or used as package inventory.

**Given** clean package-only consumers validate the new packages
**When** restore/build/runtime checks use only a staged feed with project/source references disabled and network sources constrained
**Then** consumers prove the engine graph in omitted/Disabled mode and explicitly configured Dapr/Kubernetes mode, public API/contract compatibility, registration omitted/Disabled/invalid Enabled matrices, LocalDevelopment restrictions, exact package versions/hashes, G-001 compatibility, and one authorized real Dapr/Kubernetes DEK encrypt/persist/restart/decrypt path using packaged assemblies
**And** a local project edge, build output probe, source fallback, cached unverified package, fake crypto, package installation alone pretending to be production capable, or runtime requiring credentials while disabled cannot satisfy package proof.

**Given** supply-chain evidence is generated
**When** licenses, vulnerabilities, locks, SBOMs, provenance/attestations, signatures where repository policy requires them, and build identities are verified
**Then** each package and the 15-package set bind repository/source SHA, normative digest, version, workflow/build authority, dependency graph, hashes, build time, and staged/published destination with no unresolved policy violation
**And** missing/stale/mismatched SBOM/provenance, unapproved vulnerability/license exception, unsigned artifact where required, mutable ref, or evidence copied from source-mode output blocks release authority.

**Given** one package or release phase fails
**When** orchestration evaluates restore/build/test/pack/validate/sign/attest/publish/read-back
**Then** the set fails closed before later irreversible publication where possible, records exact per-package/phase disposition, and never reports a partial set as the EventStore release
**And** retry cannot repack different bytes under the same version, omit the required engine or backend qualification, overwrite an immutable artifact, publish NuGet after a failed prerequisite, or infer registry success without authenticated hash/read-back evidence.

**Given** an external release is not separately authorized or has not occurred
**When** Story 8.8 evidence is described
**Then** local/staged results are explicitly `evidence-ready` only and package IDs/versions are not claimed published, available, catalog-exposed, or consumed externally
**And** branch merge, release workflow presence, semantic-release plan, credentials existing, story completion, or package build does not authorize a tag, NuGet push, registry mutation, release record, or downstream dependency update.

**Given** separately authorized publication executes
**When** immutable provider read-back completes
**Then** all 15 exact package ids/versions/hashes plus symbols/provenance are present at the approved destination, the release/tag/source/workflow identities agree, no partial/foreign output exists, and any failure remains non-authorizing for consumer migration
**And** credentials, provider private responses, or signing material are not retained in evidence; a successful push command without immutable authenticated read-back is insufficient.

**Given** Story 8.8 completion is requested
**When** manifest/solution/inventory guards, Release build/test, deterministic two-pass pack, package validator, API/dependency/security scans, package-only consumers, real packaged Dapr/Kubernetes path, SBOM/provenance checks, and applicable external-publication read-back run
**Then** an immutable packet binds source SHA, normative/predecessor identities, 15-package manifest hash, package/version/raw hashes, tool/workflow identities, commands/results, destination/authorization state, limitations, and named Release/Security/EventStore/Test approvals
**And** Story 8.9 remains blocked until that exact packet explicitly authorizes consumer parity and the Parties maintainer separately authorizes its repository scope; no Parties edit, provider deletion, rollback-path removal, production enablement, or G5 claim occurs here.

### Story 8.9: Parties Dual-Provider Parity

As a Parties maintainer,
I want the retained local provider and shared engine proven against the same domain behavior,
So that migration does not transfer legal policy or erase the rollback path prematurely.

**Requirements coverage:** Primary ownership of FR37's named-consumer dual-provider parity slice; supporting NFR1–NFR4, NFR7, NFR12, NFR16, and NFR19 tenant-safe compatibility, failure, persisted evidence, and no-leak behavior.

**Architecture constraints:** AD-10, AD-12, AD-22, and AD-23. Parties owns its repository, policy, erasure orchestration, certificates/reports, and migration authorization; it consumes exact EventStore packages, retains its v1 path, and provides persisted parity evidence without EventStore taking a source dependency on Parties.

**UX coverage:** No EventStore UX implementation applies. Parties retains all domain legal-policy, Art.20/Art.30, erasure, certificate/report, and user-facing copy; parity must prove those outcomes stay truthful and accessible through the consumer's own requirements.

**Dependencies:** Story 8.8 must be complete with an exact approved package-set packet and explicit Story 8.9 authorization. Before any Parties read/change, its maintainer must separately authorize the exact repository, baseline SHA, files, test environment, branch/PR/mutation scope, and retained rollback boundary.

**Selected shared backend (approved planning, 2026-11-08):** Dapr Cryptography with the 8.12-qualified Kubernetes key/record profile. Dual-provider parity compares the retained Parties legacy provider with the shared engine, not two new custody services. Exact historical key versions, all written key-record schemas and their new authority/capability requirements join the existing mixed-history and rollback matrix; separately scoped Parties authority remains mandatory. Azure 8.6 is retained/deferred and is not substituted as evidence for this path.

**Current reconciliation:** Story 8.9 is backlog and dependency-blocked. Parties is not a root-declared submodule and no checkout is authorized or modified here. Story 8.1 records historical consumer evidence at SHA `4378dede55d92e489caf7aad63d6c2892e6f856d`: a local `json+pdenc-v1` provider/reader, local `PersonalDataAttribute`, graph inspector, erasure/certificate state, and no production Key Vault SDK. That baseline must be reverified under fresh maintainer authority; it is not current mutation permission.

**Acceptance Criteria:**

**Given** Story 8.9 activation is requested
**When** EventStore and consumer authority preflight runs
**Then** it verifies the Story 8.1 digest, the selected-path Story 8.2–8.5, 8.12, 8.7 and 8.8 evidence/package ids/versions/hashes/provenance, exact current Parties source SHA and clean scoped baseline, maintainer identity/authorization receipt, environment/data/provider permissions, intended branch/PR, and rollback retention agreement
**And** a historical SHA, EventStore approval, package availability, planning story, local checkout, contributor access, or inferred ownership cannot authorize Parties changes or test data/provider mutations.

**Given** Parties current protection, policy, erasure, export, and certificate paths are inventoried
**When** the approved historical Appendix B evidence is reconciled
**Then** every local `json+pdenc-v1` event/snapshot reader/writer, redacted path, marker/path discovery rule, key/erasure store, provider registration, test fixture, Art.20/Art.30 flow, certificate/report field, UI/copy owner, and failure behavior maps to retain, adapt, compare, or explicitly exclude with current source evidence
**And** drift is not silently normalized, completed local safeguards are not deleted/reimplemented, and a similarly named EventStore contract is not assumed equivalent without behavior/byte proof.

**Given** Parties adapts its policy to the shared engine
**When** the EventStore package is consumed
**Then** a Parties-owned adapter maps the exact local `PersonalDataAttribute` and natural-person rules to approved EventStore policy/path contracts with stable id `parties-personal-data-v1-compat`, deterministic precedence and selection, while erasure state maps through a Parties-owned `IErasureStateProvider` adapter with explicit absent-record/epoch semantics
**And** EventStore does not reference Parties, infer sensitivity/legal basis from names, replace Parties orchestration/certificates/reports, confuse the two marker types, or accept unknown/ambiguous selection/erasure state.

**Given** dual-provider configuration is introduced
**When** source/package and environment graphs are inspected
**Then** Parties consumes exact Story 8.8 packages/hashes with no EventStore project/source edge in package mode, retains the local v1 provider/reader/writer and fixtures, adds the shared v2 provider behind an explicit tenant/domain deployment fence, and exposes one selected writer plus all required readers per authorized mode
**And** package presence, DI order, broad feature flag, environment default, or rollout percentage cannot select a writer; no plaintext/no-op fallback, duplicate writer, or early local-path removal is allowed.

**Given** the same representative Parties object graphs and policies run through both providers
**When** selection/golden parity executes
**Then** selected canonical fields/subtrees and excluded/null/redacted values match the approved semantic parity matrix, legacy v1 bytes remain byte-readable by the retained reader, v2 bytes match EventStore goldens, and intentional v1/v2 cryptographic/path-format differences are documented rather than forced byte-equal
**And** a difference in selected personal data, tenant/scope identity, erasure state, natural-person rule, custom-converter handling, or unknown field fails parity before rollout.

**Given** retained legacy, v1, redacted, and new v2 events/snapshots coexist
**When** create/read/rehydrate/publish/project/rebuild/query/export/Admin-domain-equivalent and restart paths execute
**Then** every sequence routes through its recorded reader, resulting domain state and authorized observable outcomes agree, first unreadable data stops dependent work, and persisted event/snapshot/key/fence/checkpoint/provider evidence is correlated without content leakage
**And** status/mock/serialization-only evidence, snapshot success without event history, skipped unreadable records, checkpoint advance, cross-tenant match, or test-only provider cannot establish parity.

**Given** Parties erasure/legal workflows run under each provider
**When** Pending, Invalidating, Invalidated, Deleted, Unknown, Unavailable, Denied, restore, backup-copy, and retained-history states are exercised
**Then** domain orchestration, access/read/write gates, reports/certificates, Art.20/Art.30 outputs, audit attribution, and wording remain Parties-owned and truthfully distinguish online invalidation from final approved-copy expiry/destruction
**And** shared key mechanics, a primary-row/cache delete, Azure soft-delete, EventStore typed outcome, or dual-provider parity cannot make a legal decision or overclaim completed erasure.

**Given** provider/service/state failures are injected
**When** local and shared paths encounter missing/deleted/denied/unavailable/malformed/tampered/opaque data, stale cache, lifecycle regression, cancellation, crash/restart, or ambiguous mutation
**Then** each path follows its approved bounded behavior, preserves stable operation/evidence identity, emits compatible domain-safe outcomes where semantics agree, and keeps every persisted/consumer state recoverable or explicitly blocked
**And** one provider's permissive behavior cannot lower the shared contract, raw provider/local exception text cannot become UI/certificate/report copy, and failure never selects the other writer/plaintext silently.

**Given** no-leak and tenant-isolation evidence runs
**When** logs, traces, metrics, errors, Admin/support surfaces, exports, Art.20/Art.30 artifacts, audits, certificates/reports, test artifacts, and browser/UI outputs are scanned with the sentinel corpus
**Then** only explicitly authorized domain plaintext destinations and bounded safe identifiers/reasons contain permitted values, while protected/key/provider/credential/other-tenant data remains absent
**And** an authenticated/administrator role does not waive minimization, provider-private detail, cross-tenant denial, or evidence-redaction rules.

**Given** rollout, switchback, or test cleanup occurs
**When** maintainer-approved mutations are applied
**Then** exact configuration, package, deployment generation/fence, data/provider resources, evidence retention, and revert procedure are recorded; the local provider/readers/writer and rollback path remain available and tested after shared-provider proof
**And** the story does not delete local code/keys/fixtures, lower highest-written/lifecycle state, modify unauthorized Parties files, merge/push/deploy without separate authority, or treat a clean dual-provider run as G5.

**Given** Story 8.9 completion is requested
**When** package-only dependency proof, policy/field parity, all mixed event/snapshot/domain flows, erasure/legal/certificate/report outcomes, failure/rollback-switchback, tenant isolation, persisted state/provider evidence, and recursive no-leak scans run at the exact authorized Parties SHA
**Then** an immutable packet binds EventStore source/spec/package hashes, Parties repository/SHA/diff, provider configurations, commands/results, persisted evidence, limitations, and named Parties maintainer/Security/EventStore/Test approvals
**And** only Story 8.10 may be explicitly authorized; Parties changes remain subject to its own merge/deploy authority, the retained local path is not removed, and no package release, production rollout, erasure certificate, infrastructure deletion, or G5 claim exceeds the packet.

### Story 8.10: Post-v2-Write Rollback Rehearsal

As an operations owner,
I want rollback rehearsed after the newest durable format has been written,
So that rollback evidence proves history safety rather than only a pre-write DI switch.

**Requirements coverage:** Primary ownership of FR37's exercised post-v2 rollback slice; supporting NFR7 no-silent-loss, NFR12 durable compatibility, NFR16 persisted evidence, and NFR19 downgrade/rollback-after-newest-format safety.

**Architecture constraints:** AD-6, AD-11–AD-13, and AD-23. Immutable history is read in place, format/lifecycle watermarks never decrease, rollback retains all required v2 readers/backend/keys, and any consumer/deployment/provider mutation remains separately authorized and evidence-bound.

**UX coverage:** No EventStore UX implementation applies. Operator/Parties status, audit, reports, and support artifacts must distinguish rollback prepared, authorized, executing, verified, blocked, and failed without exposing payload/key/provider details or claiming erasure/migration.

**Dependencies:** Story 8.9 must be complete with exact EventStore package and separately authorized Parties dual-provider evidence that explicitly authorizes Story 8.10. Operations, Parties, Security, provider/IaC, deployment, test-data, and cleanup actions require exact environment/scope authority before execution.

**Current reconciliation (2026-11-08):** Story 8.10 is backlog and dependency-blocked. The selected shared engine release and Dapr/Kubernetes key-record profile, real v2 event/snapshot history, dual-provider Parties proof, v2 watermark and approved rollback deployment remain unproven. Event V2 readability alone cannot qualify a target that lacks the successor wrapped-key reader. The Story 8.1 procedure is normative planning authority only; mock data or switching registration before any v2 write cannot satisfy this story.

**Acceptance Criteria:**

**Given** Story 8.10 activation is requested
**When** predecessor and rehearsal-authority preflight runs
**Then** it verifies the applicable Story 8.1–8.5, 8.12 and 8.7–8.9 digest/evidence/package/consumer chain, exact EventStore and Parties SHAs, approved isolated environment and tenant/domain scope, provider/key/data/backup permissions, deployment identities, maintenance window, rollback/abort/cleanup plan, and named Operations/Parties/Security authorization receipts
**And** a plan, historical evidence, generic deployment access, unbound environment, production data/key, or story completion cannot authorize the rehearsal.

**Given** the pre-rollback baseline is prepared
**When** real shared-provider writes execute
**Then** at least one approved Parties aggregate persists and publishes a real `pdenc-v2` event and protected v2 snapshot through package-consumed production paths, advances `HighestWrittenFormat=V2`/epoch under the approved generation, projects/queries successfully, and records exact event/snapshot/key/index/lifecycle/fence/lease/audit/provider/checkpoint evidence before restart/re-read
**And** synthetic bytes injected directly into storage, mock provider, source reference, snapshot-only write, status code, or unpersisted golden cannot establish the irreversible baseline.

**Given** rollback is initiated
**When** the scoped tenant/domain is drained
**Then** new commands stop, in-flight writes/publications/lifecycle/provider operations and capability leases settle or reconcile, ambiguous states are resolved or block progress, and a content-bound before snapshot records all relevant durable/provider/deployment identities and counts
**And** rollback does not start while a write can race, an unreadable/unknown operation exists, evidence is incomplete, or draining silently discards queued/accepted work.

**Given** the rollback target is selected
**When** compatibility and custody are verified
**Then** the exact last-known-good reader release supporting both event V2 and every written wrapped-key schema, approved spec/fixture/package hashes, qualified Dapr/Kubernetes component/profile and exact historical key Secrets, all required wrapped records/KEK versions/lifecycle state, and exact retained `parties-pdenc-v1` writer/reader/fixtures are present and healthy
**And** a v1-only/no-op binary, missing key/version, disabled reader, alternate package bytes, unavailable backend, removed local path, or unverified backup dependency makes rollback blocked rather than selecting plaintext/read omission.

**Given** a rollback deployment generation is authorized
**When** fence/configuration transition executes
**Then** a fresh generation containing v2 readers plus the exact legacy writer opens, the previous generation drains for the lease window, and `ApprovedWriteMode=RollbackLegacy`, `LegacyWriterId=parties-pdenc-v1`, a greater approval epoch/id, and named operator authorization are committed atomically while `HighestWrittenFormat=V2`/highest epoch remain unchanged
**And** `Mode=Disabled`, `ReadOnly` presented as restored service, `CompatibilityLegacy` after v2, lowered/cleared watermark, old generation still serving, package removal, or provider/key deletion is rejected.

**Given** rollback mode is live
**When** retained mixed history is exercised
**Then** a stream containing legacy, v1, redacted where applicable, and real v2 events rehydrates in sequence; a new command writes the exact approved v1 format; persistence, publication/recovery, live/rebuild projection, query, authorized Admin/read path, audit, and restart/re-read all produce the expected domain state and exact stored formats/checkpoints
**And** v2 history remains authenticated through the qualified Dapr/Kubernetes backend using the recorded key versions, no event is rewritten/re-encrypted/skipped, no projection checkpoint jumps unreadable data, and new plaintext/v2/unknown writer output is forbidden in RollbackLegacy.

**Given** a real protected v2 snapshot exists before rollback
**When** snapshot load and replay behavior are tested after rollback
**Then** the retained v2 reader authenticates/deserializes it under the exact registered type/context, and injected unreadable/opaque protected-snapshot cases remain stored, record bounded evidence, and fall back to canonical event replay only when all events are readable
**And** rollback does not delete/rebuild an unreadable protected snapshot to make the test pass, use plaintext fallback, or treat successful event replay as proof the snapshot was readable.

**Given** failure occurs during drain, generation/fence change, deployment, v2 read, legacy write, publication, projection, provider access, restart, or evidence collection
**When** the procedure responds
**Then** it stops at a named safe checkpoint, keeps irreversible watermarks/lifecycle/key state monotonic, preserves v2 readability prerequisites and retained legacy path, reconciles stable operations, records exact blocked/failed disposition, and follows the approved forward-fix or previous-v2-capable recovery path
**And** no retry blindly replays a mutation, no error downgrades to plaintext/no-op, no evidence gap is relabeled success, and provider outage is stated honestly as preventing v2-history availability rather than solved by rollback.

**Given** tenant isolation and no-leak controls are challenged
**When** wrong-tenant/context, tampered envelope, denied provider, stale cache, expired identity, malformed legacy/v2 data, cancellation, and sentinel-corpus cases run before/during/after rollback
**Then** each fails at the approved boundary with no state/checkpoint mutation, raw data disclosure, or authorization drift, and logs/traces/metrics/audits/evidence/reports expose only constructive safe fields
**And** maintenance/operator/administrator authority never permits cross-tenant decrypt, raw key/provider detail, protected bytes, payloads, credentials, or stack traces.

**Given** the rehearsal completes
**When** after-state is compared with the content-bound before-state
**Then** all expected events/snapshots/key records/indexes/lifecycle/fence/generation/lease/audit/provider versions/checkpoints and formats are accounted for, the new v1 write and old v2 history remain durable/readable across restart, residual resources and cleanup/retention state are explicit, and a fresh preflight is required to return to v2 writes
**And** the procedure does not remove engine/adapter/keys/local provider, claim data migration or erasure, authorize production rollout, or imply a future binary may drop v2 readers.

**Given** Story 8.10 completion is requested
**When** the authorized real post-v2 procedure, mixed-history domain flow, snapshot retention/fallback, fault/abort/recovery cases, tenant/no-leak controls, and independent before/after persisted/provider/deployment verification pass
**Then** an immutable packet binds exact EventStore/Parties SHAs, normative/package/configuration/provider identities, authorization receipts, timestamps, commands/results, raw evidence hashes, limitations, and named Operations/Parties/Security/EventStore/Test approvals
**And** only Story 8.11 may be explicitly authorized; rollback evidence does not remove the retained path, close G5, grant release/deployment/erasure authority, or permit any unapproved external mutation.

### Story 8.11: G5 Evidence And Approval Closure

As a platform security owner,
I want one content- and identity-bound G5 closure packet,
So that Parties migration can proceed only against a proven shared capability.

**Requirements coverage:** Primary closure ownership of FR37 and NFR19 for the complete optional payload-protection capability; supporting closure evidence for NFR1–NFR4, NFR7, NFR9–NFR12, and NFR16–NFR17 without replacing their primary epic owners.

**Architecture constraints:** AD-11–AD-13 and AD-23. Closure is derived from immutable source/package/provider/consumer/persisted evidence and authenticated approvals, never from story status; the decision performs no release, deployment, provider, consumer, or rollback-path mutation.

**UX coverage:** No EventStore UI implementation applies. Documentation and consumer/operator wording must truthfully distinguish disabled, configured, conformant, experimental, available/G5, unreadable, rollback, and erasure states while Parties retains legal-policy and user-facing UX/copy.

**Dependencies:** Story 8.10 and every applicable Story 8.1–8.5, 8.12 and 8.7–8.9 evidence packet must be complete, mutually consistent, and explicitly authorize Story 8.11. The named EventStore, Security, Release, Operations, Parties, and Test/Vector roles must approve the exact final packet under the PRD Assurance Control; missing authority is a valid non-closure result. **Assurance (2026-09-26 owner decision):** while the owner-role registry names one human, that authenticated person may hold every role, as in Story 8.1 approvals `AR-20260801-01`, `AR-20260913-01`, and `AR-20260914-01`. Each role decision is recorded separately, and the G5 verdict is labelled `single-maintainer-attested`, never `independent`. In this story's evidence criteria, "independent" means re-derived from retained raw evidence and, for cryptography, reproduced by separate toolchains (normative §16.4 and §18), not a second person. The normative Story 8.1 digest is unchanged.

**Current reconciliation:** Story 8.11 is backlog and dependency-blocked. The current guide correctly describes only provider-neutral hooks/no-op behavior and states that the shared engine, `pdenc-v2`, production backend, and G5 are unavailable. Original core, compatibility, lifecycle and neutral-binding evidence retains its recorded scope; it does not prove the selected Dapr/Kubernetes successor, packaged Server path, Parties parity or post-v2 rollback. Sprint status cannot substitute for that proof. The required future output is `_bmad-output/implementation-artifacts/8-11-g5-evidence-and-approval-closure.md`.

**Acceptance Criteria:**

**Given** Story 8.11 activation is requested
**When** predecessor and evidence-root preflight runs
**Then** it verifies the unchanged approved Story 8.1 normative digest/authorization history plus exact immutable selected-path Story 8.2–8.5, 8.12 and 8.7–8.10 packets, EventStore and Parties source SHAs, package/version/raw hashes/provenance, Dapr runtime/component/key-profile/environment identities, test-data scope, rollback transcript, and explicit Story 8.11 authorization
**And** missing, mutable, stale, rejected, superseded, path-escaping, digest-mismatched, untrusted, or incompatible evidence blocks closure before a packet can claim G5.

**Given** normative completeness is crosswalked
**When** Story 8.1 sections 2–16, appendices, the approved 8.12 successor supplement with explicit profile-specific obligation/vector mappings, accepted decisions/limitations, FR37/NFR19, AD-23, package/consumer/rollback gates, and every applicable original V001–V138 and successor vector are mapped
**Then** every obligation has exactly one owning story, exact artifact/hash, command/result/count, test tier/environment, disposition, reviewer, limitation, and retained evidence path; shared evidence links rather than duplicating or laundering ownership
**And** an unowned vector, open material finding, skipped/empty/quarantined required test, “not applicable” without normative basis, screenshot/status/mock/interface-only proof, or evidence from another source/package/provider identity prevents closure.

**Given** cryptographic and contract evidence is independently verified
**When** owner goldens, atomic inputs, path manifest, AAD, envelope, hashes, public APIs, compatibility matrices, bounds, parser/mutation/fuzz corpus, cancellation, owned-buffer zeroing, and recursive no-leak results are reproduced
**Then** approved Node/Python/.NET or other accepted independent toolchains agree byte-for-byte and every durable/public contract matches the frozen digest and released package surface
**And** self-round-trip, shared implementation masquerading as independence, normalized comparison, copied expected bytes, source-only success, or changed vector/baseline cannot close the cryptographic boundary.

**Given** implementation and persisted-path evidence is verified
**When** provider-neutral core, policy/key lifecycle, historical routing, Server event/snapshot integration, fleet fences/watermarks, crash/reconciliation, restore, publication, projections, APIs/Admin, and restart paths are cross-checked
**Then** exact stored event/snapshot/key/index/lifecycle/fence/generation/lease/operation/audit/checkpoint records prove successful and failure outcomes through production code with tenant isolation and no silent loss
**And** an HTTP result, log, metric, mock call, configuration, one state row, or UI display cannot substitute for coordinated persisted/provider end-state evidence.

**Given** selected Dapr/Kubernetes backend evidence is independently inspected
**When** exact runtime/component/profile, Alpha support-posture acceptance, key/Secret version identities, workload RBAC, component/API scopes, software-key custody, at-rest protection, backup/restore/old-key retention, gRPC Encrypt/Decrypt/restart/rotation/rewrap, state capabilities, fault classifications, buffer/cache handling, sidecar diagnostics and no-leak artifacts are validated
**Then** they bind to the same approved successor spec/source/package/environment/test interval and prove the selected software-KEK profile and every written key-record schema, with explicit Kubernetes/etcd/sidecar-memory and recoverable-copy limitations
**And** a mock/localstorage fixture, package/configuration presence, broad or unverifiable permission, missing key-version/copy evidence, or unaccepted Alpha/custody limitation blocks production-conformant/G5 wording; software custody never implies hardware isolation or all-copy destruction.

**Given** package and release evidence is independently inspected
**When** the 15-package manifest, solution/inventory, common version, `.nupkg`/`.snupkg` hashes, dependency graph/locks, package-only consumers, SBOM, license/vulnerability results, provenance/attestation/signature policy, and applicable immutable provider read-back are compared
**Then** the new engine package and full 15-package set, with the Azure companion retained non-packable/deferred, bind to the same approved source/workflow/release identity with no project/source fallback or partial publication
**And** staged/evidence-ready artifacts are not described as externally available, an incomplete or extra-package/mixed-version release fails, and missing external release authority/read-back remains an explicit availability blocker rather than inferred success.

**Given** Parties consumer evidence is independently inspected
**When** exact repository/SHA/package hashes, maintainer authority, policy/field parity, erasure adapter, retained v1 reader/writer/fixtures, dual-provider selection/fences, mixed event/snapshot/domain flows, Art.20/Art.30 and certificate/report truthfulness, tenant isolation, failure/no-leak, and retained rollback path are validated
**Then** consumer behavior and ownership remain compatible with the shared capability at the exact approved identity and no EventStore-to-Parties dependency or unapproved migration exists
**And** EventStore evidence, a package reference, a clean unit test, or dual-provider configuration cannot substitute for separately authorized persisted Parties proof.

**Given** the post-v2 rollback packet is independently inspected
**When** before/after event/snapshot/key/provider/fence/watermark/checkpoint/audit state, drained generations, exact RollbackLegacy writer, mixed-history read, new v1 write, publish/project/rebuild/query/Admin/restart, failure recovery, and retained v2 reader/backend/key/local path are reproduced
**Then** rollback is executable after real v2 writes without decreasing `HighestWrittenFormat=V2`, rewriting history, losing data, exposing plaintext, or stranding snapshots/events
**And** a pre-write DI switch, ReadOnly mode, mock data/provider, removed package/key/local path, or unverified provider outage behavior cannot satisfy rollback safety.

**Given** documentation and operational guidance are reconciled
**When** `docs/guides/payload-protection-and-crypto-shredding.md`, package/readme/generated inventory/release notes, deployment/configuration, identity/RBAC/network, rotation/rewrap, outage, cache/lifecycle, backup/restore, erasure-evidence, rollout, rollback, troubleshooting, and support-safety content are reviewed
**Then** they describe only behavior proven by the exact packet, retain disabled/no-op and historical compatibility guidance, identify irreversible watermarks/limitations/owner boundaries, and use commands/ids/options matching released artifacts
**And** stale “unavailable” wording is updated only if availability proof passes, while docs never call package presence/configuration, online invalidation, Azure soft-delete, or G5 complete erasure/legal compliance or permission to remove retained readers.

**Given** known limitations and residual risks are reviewed
**When** value/field bounds, whole-snapshot protection, v1 no-AAD history, shared-KEK blast radius, Dapr/Kubernetes latency, API availability and key-custody outage, managed-memory zeroing limits, retained backups/copies, no full downgrade after v2, and experimental/unavailable states are dispositioned
**Then** each has an accountable owner, accepted/rejected decision, operating control, monitoring/review trigger, and exact effect on availability/G5
**And** open material risk, unaccepted limitation, unknown protected copy, expired approval, or a qualification omitted from docs/packet keeps the decision non-authorized.

**Given** the final immutable packet is assembled
**When** structure and tamper/path validation run
**Then** `_bmad-output/implementation-artifacts/8-11-g5-evidence-and-approval-closure.md` binds exact schema/version, normative digest, source/package/provider/consumer/deployment identities, indexed evidence paths and raw hashes, UTC commands/results/counts, findings/limitations, approval subjects, and deterministic decision inputs with no symlink/reparse/path traversal or mutable external reference
**And** raw payload/key/credential/provider-private/tenant data is absent, evidence cannot be spliced across identities, and changing any bound artifact invalidates the decision.

**Given** final approval is requested
**When** the EventStore owner, named Security Reviewer, Release owner, Operations owner, Parties maintainer, and Test/Vector reviewer roles each record an authenticated `Approved` or `Rejected` decision for the same packet hash with UTC timestamp, evidence reference, scope, and bounded conditions, made at least 24 hours after the last authored change to the packet (PRD Assurance Control)
**Then** unanimous required approval with no open blocker yields `G5 available`, labelled with its achieved assurance level (`single-maintainer-attested` while the registry names one human), and permits the selected-path Parties G5 status transition under the exact recorded scope; Epic 8 rollup still requires every tracked story to complete, including retained/in-progress Azure 8.6; any other state yields a deterministic non-authorized verdict naming blockers
**And** group aliases, an implementing agent's or other tool persona's approval, one role decision counted for another role, a decision inside the separation window, self-approval labelled `independent`, implied silence, issue/story status, approval of an earlier hash, majority vote, or an approval conditioned on missing future evidence cannot close G5.

**Given** the G5 decision is recorded
**When** downstream authority is evaluated
**Then** it states precisely which shared capability/package/provider/consumer identities are available and which retained paths/limitations remain, and any later drift requires revalidation under the packet's rules
**And** the decision itself performs or authorizes no package publication, registry mutation, Azure provisioning/key deletion, deployment/production enablement, Parties merge/edit, local-provider/reader removal, backup destruction, erasure certificate, or other external mutation without its separate owner-bound workflow.

**Given** Story 8.11 completion is requested
**When** independent crosswalk, cryptographic, persisted Server, real Dapr/Kubernetes, release/package-only, Parties, post-v2 rollback, documentation, limitation, no-leak, immutable-packet, and approval validation all pass
**Then** the packet records the reproducible final verdict; only a fully approved `G5 available` verdict closes FR37/NFR19 for the selected on-premises capability, while Epic 8 remains open until every tracked story is complete and a non-authorized verdict leaves exact blockers open without weakening prior evidence
**And** no hidden exclusion, stale identity, skipped required proof, ambiguous approval, overclaim, legacy-path deletion, or unbound external action is accepted.

### Story 8.12: Dapr Kubernetes Cryptography And Wrapped-Key Conformance

As an EventStore maintainer,
I want a qualified stock-Dapr Kubernetes cryptography backend and versioned wrapped-key storage,
So that on-premises payload protection uses the built-in component with exact historical reads and lifecycle safety.

**Requirements coverage:** Supporting FR37, NFR12, NFR16, NFR17 and NFR19. Primary ownership and whole-capability closure remain with existing slices and 8.11; this is post-MVP work.

**Architecture constraints:** AD-5, AD-12, AD-13, AD-23 and AD-24, plus PRD §8.4. Preserve actor ownership, pdenc-v2 event/snapshot bytes and AAD, old key-record interpretation, typed failures, owned-buffer clearing, durable reservation/completion, monotonic authority and rollback. No custom runtime, direct provider/Kubernetes application client, new custody service, third adapter package or evidence subsystem is selected.

**Dependencies:** Compatible 8.1–8.5 evidence; the accepted P1/P2 policy direction in [the 2026-11-08 proposal](sprint-change-proposal-2026-11-08.md); an approved exact successor supplement; and the qualified latest-runtime input from 3.21/Builds. Platform owns key provisioning/custody and real target rehearsal; EventStore owns runtime semantics and tests. Existing capacity work remains a separate 8.7 prerequisite. Execution order is **8.12 before 8.7**, followed by 8.8–8.11; Azure 8.6 stays retained/incomplete/deferred.

**Current reconciliation (2026-11-08):** Backlog. The official 1.19.1 runtime returned 501 for subtle get-key/wrap/unwrap. Its supported streaming APIs round-tripped a synthetic 32-byte DEK using localstorage and RSA-3072, producing 689 bytes; this is HTTP/local diagnostic evidence only. The selected production component is `crypto.dapr.kubernetes.secrets/v1` with gRPC Encrypt/Decrypt. Its Alpha support posture, versioned wrapped-DEK schema and proposed 2,048-byte successor bound require exact-spec acceptance and real qualification. The old V1 512-byte limit remains unchanged. Planning approval supplies no crypto authority transition or Server activation.

**Acceptance Criteria:**

**Given** the frozen base
**When** the successor is specified
**Then** its exact key-record schema, wrapper bound/algorithm, logical key inventory, failure mapping, options, authority/generation transition and downgrade rules are approved without rewriting predecessor approvals.

**Given** `crypto.dapr.kubernetes.secrets/v1` and the approved source graph
**When** production gRPC Encrypt/Decrypt protects a fresh 32-byte DEK
**Then** exact versioned key selection, bounded complete output and restart/rotation historical recovery pass
**And** unsupported or malformed output produces no plaintext/fallback, event/snapshot pdenc-v2 and AAD remain byte-identical, and no unimplemented subtle API or private runtime is required.

**Given** V1 records, new key records and mixed event history
**When** readers, reservation/completion, rewrap, erasure and restore run
**Then** old records retain their exact interpretation, new records require the new capability, and persisted key/lifecycle/fence/index end-state proves each transition
**And** new-schema roots reject older readers/writers; immutable version addresses and current-write-generation authority prevent alias substitution or silent root conversion.

**Given** cancellation, outage, missing/denied keys, corruption, loss of response or authority change
**When** a real operation fails
**Then** bounded typed outcomes, current authorization, ownership/clearing and monotonic state remain correct
**And** uncertainty is retained without fabricated absence or deletion; one combined budget bounds all client/sidecar/component work and diagnostic sentinels cover those channels.

**Given** real Kubernetes qualification
**When** app/component scopes, workload RBAC, sidecar/API authentication, immutable version discipline, key rotation, old-key retention, backup/restore and diagnostics are inspected
**Then** the selected component/profile and remaining custody limitations are proven or explicitly blocked
**And** localstorage/mocks cannot substitute; private KEKs stay outside application code, while sidecar/Kubernetes/etcd/recovery copies and Alpha limitations remain explicit without all-copy-erasure claims.

**Given** completion is requested
**When** affected unit/golden/compatibility and real-Dapr/Kubernetes tests execute
**Then** every selected case passes with zero live skips, evidence is retained in the owning spec plus CI, and only the bounded 8.7 handoff can be authorized
**And** no release, deployment, Azure completion or G5 follows; both future projects remain non-packable and the current manifest stays at 14 until the 8.8 gate.

**Implementation handoff:** First draft and approve `_bmad-output/implementation-artifacts/spec-8-12-dapr-kubernetes-cryptography.md` and its separately identified normative amendment. After that approval, extend the existing core/state codecs/coordinators, `PayloadProtection.Tests` and `PayloadProtection.LiveSidecar.Tests`. Platform's scoped versioned-Secret provisioning, custody/recovery and rehearsal task stays in its owning repository.

<!-- Epic 8 story set confirmed complete for planning, including prerequisite Story 8.12. -->

## Epic 9: Phase 4 Gate Decisions Are Machine-Enforced And Approved At A Declared Assurance Level *(Retired by supersession 2026-11-29)*

*Historical summary:* Gate evaluators can prove which failed gate a corrective change is authorized to fix, and that every high-risk gate result was validated in sealed CI and approved at the Assurance Control level the owner-role registry requires, with that level labelled on every result. Stories 9.1–9.2 were added by `sprint-change-proposal-2026-09-26.md`; Stories 9.3–9.5 by `sprint-change-proposal-2026-10-07.md`. Per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md), Story 9.1 (retired 2026-10-23) and Stories 9.2–9.5 (retired 2026-11-29) are closed `done` by supersession in favor of standard GitHub PR + required green CI checks + explicit maintainer PR approval/merge.

### Story 9.1: Corrective-Work Authorization Record And Validator

As a Product owner,
I want every gate-closing corrective change bound to a content-addressed authorization record,
So that no failed gate is "fixed" by an unauthorized, overbroad, or out-of-path change.

**Requirements coverage:** Primary OR28; supporting G-BASELINE.

**Architecture constraints:** None new; PRD §0 defines the record and validator contract.

**Dependencies:** None. **Bootstrap rule:** PRD §0 cannot validate this story's own handoff, so a dated owner authorization naming its allowed paths (`tools/validate-corrective-work-authorization.py`, its tests and fixtures, the record schema, and a new CI workflow file) is recorded in the story before development starts.

**Acceptance Criteria:**

**Given** a record at `_bmad-output/implementation-artifacts/evidence/corrective-work-authorizations/<gate>/<authorization-id>.json`
**When** `python3 tools/validate-corrective-work-authorization.py <record> --changed-paths-from <baseline-sha>` runs
**Then** it validates every field PRD §0 enumerates, including `corrective-work-only: true` with every readiness, release, deployment, production, migration, and removal flag `false`
**And** it rejects missing, expired, revoked, mismatched, overbroad, or out-of-path authority.

**Given** a completed corrective diff
**When** postflight validation runs
**Then** it binds the derived output-subject digest
**And** any later output-subject change invalidates the record.

**Given** the validator's rejection paths
**When** its tests run
**Then** each rejection path is proven by a checked-in negative fixture observed failing, alongside a positive control
**And** no guard is green by construction.

**Given** the validator is complete
**When** CI runs on `main`
**Then** it runs as a blocking check from a new workflow file
**And** `docs/ci.md` is not edited unless a Story 4.15 reseal is planned.

**Current reconciliation (2026-10-23):** Superseded by the [evidence-storage simplification spec](../implementation-artifacts/spec-evidence-storage-simplification.md), which deleted this story's validator, schema, workflow, tests and fixtures; the row is closed `done`. A future corrective-work exception is re-specified by its owning story when scheduled.

### Story 9.2: Phase 4 High-Risk Gate Matrix And Assurance Control

As a Test Architect,
I want each mandatory gate classified and every high-risk gate result bound to sealed CI validation plus approval at the Assurance Control level the owner-role registry requires,
So that no high-risk result overstates the assurance behind it.

**Requirements coverage:** Primary OR10 and OR13; gate G-HIGH-RISK. Absorbs the 2026-09-23 proposal §4.E transition guard for high-risk gate rows only; the all-story tracker/wrapper/epics lifecycle comparison stays with OR15 and G-BASELINE.

**Architecture constraints:** None new.

**Dependencies:** Owner-approved scoped corrective work under the current AD-12 evidence policy. The owning story/spec records its authorization and applicable approval provenance; deleted Story 9.1 tooling is not a prerequisite to restore. **Approval:** Assurance Control at the registry-computed level; while the registry names one human, the owner's time-separated attestation, labelled `single-maintainer-attested`. (The 2026-09-26 "named independent reviewer" blocker was superseded the same day because the owner is the project's only person.)

**Execution clarification (approved 2026-11-15):** The owner's `/bmad-build 9.2` request authorizes this scoped work, recorded in `spec-9-2-phase-4-high-risk-gate-matrix-and-assurance-control.md`. Schedule 9.2 under AD-12's current story/spec-plus-CI policy; deleted Story 9.1 tooling is not a prerequisite, and do not restore deleted evidence packets, registries, manifests, seals or workflows merely because older text names them. The matrix and the owner-role registry are tracked at `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` and `_bmad-output/implementation-artifacts/owner-role-registry.json`, outside the ignored evidence folder. Record input identities, commands, results, source SHA and CI link in the owning story/spec. Preserve truthful initial FAIL behavior.

**Guarded-transition delivery (owner decisions 2026-11-15):** `spec-9-2-guarded-transition-assurance-control.md` adds the closed request/result contract, shared stdlib `evaluate`/`consume` verifier and six dedicated dispatch workflows. Consumption authenticates the exact completed successful Actions run/attempt, workflow bytes, check suite, bounded artifact, owner-written issue/PR comments and pinned predecessor reruns. Evaluation is candidate evidence only. New completion claims against NFR1-NFR4, NFR7, NFR10-NFR12 and NFR14-NFR17 are guarded; preserve historical labels and revalidate historical evidence when newly consumed. Apply the 24-hour window from authenticated latest subject-changing main push, preserving AD-26's exact ratification subject. The concrete OQ8 fixture runs its existing validator and rejection suite; synthetic platform approval demonstrates the assurance subcondition, never live authority. Missing adapters, absent Stories 3.19/3.20 consumers and mandatory adoption keep this story in progress. The fixture check `Phase 4 transition fixtures` is prepared for owner configuration; this delivery does not change GitHub settings.

**Bounded G-OQ8 consumer adoption (2026-11-15):** `spec-9-2-mandatory-oq8-gate-consumer.md` adds `tools/validate-phase-4-gate-decision.py` to both actual manual entry points: OQ8 `assured-decision` and dedicated `high-risk-gate-pass` consume mode. Only G-OQ8 governing-design availability can PASS, after fresh shared authenticated consumption, genuine validator/rejection-suite reruns and approval checks. Consumer module/CLI and the closed decision contract are sealed control inputs. Saved decisions are invocation reports and cannot replace platform verification. Ordinary push/PR/manual availability diagnostics retain their meaning and approval-free behavior. Local synthetic approval proves behavior only; delivery CI and live assured evidence are not claimed. Other business adapters, story completion, readiness, Stories 3.19/3.20 consumers and G-RUNTIME-PARITY keep Story 9.2 `in-progress`. Verification commands/results are recorded in the consumer spec; no readiness, release, deployment, migration or removal permission follows.

**Completion control (2026-11-20):** The shared [completion writer](../../tools/phase_4_story_completion.py) derives high-risk NFR coverage and consumes authenticated approval and sealed CI evidence before a guarded write. Its [Story 5.3 adapter](../../tools/phase_4_story_5_3.py) covers the NFR3/NFR4 slice for that exact story. Other high-risk stories require their own business adapters, evidence and authenticated decisions. Story 9.2 remains in progress.

**Acceptance Criteria:**

**Given** `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json`
**When** `python3 tools/validate-phase-4-gate-risk-matrix.py _bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json` runs
**Then** the matrix enumerates exactly the 17 gates PRD G-HIGH-RISK lists, each `high-risk` or a reason-coded `standard-control`
**And** omissions, unknown gates, new unclassified gates, and reasonless classifications are rejected.

**Given** a high-risk entry
**When** it is validated
**Then** it binds its exact command, trigger, subject and evidence identities, pass condition, author and evaluator roles, required and achieved assurance level, and guarded transition
**And** the assurance check rejects `independent` labels backed by fewer than two distinct human identities, self-approval or identity aliasing (one account in two roles, as in the Story 3.15 registry) labelled `independent`, tool-persona (such as `bmad:*`) or CI identities counted as human approvers, attestations less than 24 hours after the authenticated latest subject-changing push to `main`, a level below the required one, and missing seals, each proven by an observed failing fixture.

**Given** an owner-role registry fixture naming one human and another naming two
**When** the required level is computed
**Then** it is `single-maintainer-attested` for the first and `independent` for the second, with fixtures proving the switch
**And** a downstream record (`READY`, `release-available`, `production-promoted`, consumer removal) carries the lowest assurance level of its inputs.

**Given** the matrix, validator, and CI fixture suite
**When** CI runs
**Then** a required fixture job blocks merges and proves every rejection path with an observed failing negative fixture beside a positive control
**And** a separate, non-required live-evaluation job runs on every push to `main` and publishes a retrievable, content-bound PASS or FAIL without blocking merges; its result is evidence only and never a seal
**And** the matrix inputs are content-hashed so that edits invalidate the result, and the jobs use a new workflow file under the Epic 9 truthful-FAIL CI rule.

**Given** a high-risk gate result to PASS, a story recorded against a high-risk NFR to `done`, readiness, `release-available`, `production-promoted`, or consumer removal is attempted
**When** its dedicated transition workflow, owned by this story beside the matrix validator, runs for that one guarded transition
**Then** the transition is effective only when its validator retrieves a passing result from the CI platform for a required run of that workflow on the exact head SHA and workflow-file digest, under the platform's authenticated CI identity, bound to that transition and its subject and evidence identities
**And** it requires approval at the registry-computed Assurance Control level (OR10, OR13); a missing or failing seal blocks only that transition and never `main`
**And** required means enforcement by the guarded transition's validator, never a branch-protection or ruleset check on `main` that a bypass push can skip.

**Given** an owner attestation or ratification, including an AD-26 record, is consumed by a guarded transition
**When** that transition's sealed run validates the record
**Then** the record binds its required assurance level, subject digest, and authenticated attestation evidence, and the consuming run checks the required level and 24-hour separation from the authenticated latest subject-changing main push and computes and labels the achieved level
**And** the seal attaches to the transition rather than the owner record; the record never seals itself, and every downstream record carries the lowest assurance level of its inputs.

**Given** a guarded transition consumes a predecessor validator result, such as `evidence-validated`
**When** its sealed run checks that predecessor
**Then** it retrieves the validator from the pinned commit bound by the predecessor record and re-runs it inside the consuming transition's sealed run
**And** a validator-identity mismatch or failing re-validation voids the predecessor and blocks the consuming transition.

**Given** the transition seal and predecessor rejection paths
**When** their fixtures run
**Then** a missing or failing seal, a non-required live result offered as a seal, an author-supplied result file, an unauthenticated CI identity, a wrong transition, stale head SHA, changed workflow-file digest, changed subject or evidence identity, and mismatched or failing predecessor validation are each proven rejected by an observed failing negative fixture beside a positive control
**And** a truthful live FAIL leaves merges unblocked while the attempted guarded transition remains blocked; no guard is green by construction.

**Readiness and tenant handoff (21 November 2026).** For G-TENANT, consume the exact EventStore/Tenants workflow subjects and fresh-backend receipts recorded by Story 2.14. Exercise the NFR2 story-completion adapter for both spec and tracker, including a mismatched subject and missing attestation. For G-READINESS, the Product and Test owners must define the first sealable request and the subsequent authenticated consumption under PRD §11.4. Specify the 15 business and coverage inputs, subject identities, approvals, and the order for computing G-HIGH-RISK, G-READINESS and `READY`. A missing predecessor, approval or successful authenticated run must refuse the transition.

**Given** G-RUNTIME-PARITY is evaluated under this control
**When** the Assurance Control evaluation completes
**Then** that evaluation is follow-on work that reopens Story 3.15 only if it rejects the evidence
**And** any new receipt set follows the G-RUNTIME-PARITY re-mint rule.

**Audit acceptance addition (2026-11-20).** Separate the fixture inputs for a genuinely unbound gate, the G-RUNTIME-PARITY follow-on and a bound G-TENANT request missing required subjects. Assert the applicable refusal for each, including `GATE_UNBOUND` and `SUBJECT_MISMATCH`, and prove refusal precedes command execution. Run the complete transition fixture suite and report the live matrix separately. A passing fixture suite supplies no seal or attestation.

**Readiness binding order (2026-11-25).** The readiness request enrolls owner verifiers for G-OQ8, G-TENANT and G-STATUS-ID. Twelve prerequisites still refuse:

- the standard controls G-BASELINE (9.3), G-CLAUSE (9.4), G-NFR8 (6.3), G-NFR18 (6.7) and G-NFR-OWNERSHIP (9.5 owner result) enroll as artifact approvals;
- the unbound rows G-COMPAT (3.18), G-AUTH-HOSTS (5.11), G-RUNTIME-PARITY (3.15), G-PUBLICATION-AUTH (3.19), G-CONSUMER (3.20), G-MVP-COVERAGE (9.5) and G-APPEND (4.16, once owner decision D1 path A yields a qualified capability) enroll once their owners bind them.

Story 9.2 stays in progress until every enrolled path has authenticated use on its exact subject ([proposal](sprint-change-proposal-2026-11-25.md)).

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md) and [spec-phase-4-governance-simplification.md](../implementation-artifacts/spec-phase-4-governance-simplification.md), which retired the custom Phase 4 risk-matrix, transition, story-completion, and gate-decision scripts, schema, data files, and tests in favor of standard GitHub PR + required green CI checks + explicit maintainer PR approval/merge; the row is closed `done` by supersession.

### Story 9.3: Planning Baseline Manifest And Drift Guard

As a Product owner,
I want one content-bound manifest of the planning baseline and guards that compare requirements, ownership, statuses, and lifecycle values across it,
So that the PRD, architecture, UX, epics, tracker, and story records cannot silently diverge again and a hash-only refresh can never pass as reconciliation.

**Requirements coverage:** Primary OR8, the G-BASELINE validator, and the OR15 guarded lifecycle comparison; supporting OR5 and OR14.

**Architecture constraints:** None new.

**Dependencies:** Owner-approved scoped corrective work under the current AD-12 evidence policy. The owning story/spec records its authorization and applicable approval provenance; deleted Story 9.1 tooling is not a prerequisite to restore. Final baseline approval requires OR14 completion: architecture reviewer closure and either per-role AD-26 ratification or an owner-approved AD-26 baseline disposition bound to the current ratification subject digest (approved 2026-11-25 at `5070ebdcf50d9fe7a7013be67d5c872e60563acf2ca4031382d0123754080803` for G-BASELINE only, `sprint-change-proposal-2026-11-25.md` §7.1 D3; it lapses if that digest changes), final UX with substantive source reconciliation, lifecycle agreement, validated renewed epics and approval of the same source set. Building the scoped drift checks does not wait for that final approval.

**Execution clarification (approved 2026-11-09):** Detailed UX finality is satisfied for the current pair; substantive source reconciliation, architecture closure and ratification, lifecycle agreement, validation and baseline approval remain open. Schedule 9.3 under AD-12's current story/spec-plus-CI policy. Re-specify any deleted validator when scheduling its actual guard work; do not restore deleted evidence packets, registries, manifests, seals or workflows merely because older text names them. Record input identities, commands, results, source SHA and CI link in the owning story/spec. Preserve required text/ownership/status/lifecycle drift checks and truthful initial FAIL behavior. Approval of this proposal does not deliver those checks or an approved baseline. References below to older manifest, registry or validator paths are governed by that policy; they are not instructions to recreate deleted evidence machinery. Reconciliation compares FR/NFR text, stable-clause and primary ownership, affected AD constraints, UX route/security contracts, wrapper/frontmatter and tracker lifecycle accounts, and applicable approval provenance. Story 5.14 is reconciled to in progress; verify the remaining OR15 accounts against their current evidence rather than choosing the most advanced label.

**Acceptance Criteria:**

**Given** a candidate baseline manifest generated from one revision by the Story 9.3 validation lane and retained as CI output under AD-12
**When** the validator command bound by this story runs
**Then** it binds the SHA-256 of `prd.md`, `architecture.md`, the detailed DESIGN and EXPERIENCE documents, `ux.md`, `epics.md`, `sprint-status.yaml`, every story record it names, the relevant evidence digests, and the corrective scope and approval provenance in each owning spec under AD-12 and PRD §0
**And** the Story 9.3 spec records the source revision, invocation, manifest digest, findings and CI run so reviewers can verify that exact subject
**And** it rejects any digest mismatch, `draft` status, open `[ASSUMPTION]`, active or unreconciled corrective-work authorization, and any approval that predates the bytes it binds. The sole exception is an architecture whose only `[ASSUMPTION]` is AD-26 and whose `draft` status follows from it. That exception applies only while a current AD-26 baseline disposition binds the subject digest it records. A stale or missing disposition fails.

**Given** a manifest that binds an architecture digest different from the one `epics.md` records
**When** that digest is repinned in `epics.md`, the PRD §11.3 register, and the manifest
**Then** the same change adds every AD ID the newly pinned spine introduces to the **Architecture constraints** line of each affected story, starting from the staged table in `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 5)
**And** the validator rejects a repin that changes only digests, a constraint line that cites an AD ID absent from the pinned spine, and a staged story that omits its assigned AD ID.

**Given** the PRD and `epics.md`
**When** the drift guard runs
**Then** it compares PRD FR/NFR text with the epics Requirements Inventory, and PRD §7.1 and §11 primary ownership with each story's declared coverage
**And** every divergence fails with the requirement or clause ID and both texts.

**Given** every story key in `sprint-status.yaml`
**When** the lifecycle comparison runs
**Then** the tracker value, the story spec or wrapper frontmatter, and the `epics.md` current-reconciliation statement agree, or a dated reconciliation record explains the difference
**And** a tracker `done` without a spec `done` fails, with Stories 4.5, 5.2, 5.3, 5.4, and 6.1 as checked fixtures.

**Given** the current baseline
**When** the validator first runs on `main`
**Then** it reports FAIL and lists every cause it finds
**And** the story closes on that truthful result; it never refreshes, mints, or approves a digest to make the gate pass.

**Given** the validator's rejection paths and CI
**When** its tests and workflow run
**Then** each rejection is proven by a checked-in negative fixture observed failing, alongside a positive control, and no guard is green by construction
**And** the workflow follows the Epic 9 truthful-FAIL CI rule.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md`. Extended 2026-10-07 by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 5): the repin change carries the staged AD-ID propagation. Approved 2026-11-09 clarification: detailed UX is final; no digest is repinned by this correction. Substantive reconciliation, architecture closure/ratification, actual checks and final baseline approval remain pending under AD-12; Story 9.3 remains backlog.

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md); custom `G-BASELINE` planning-manifest and Python drift-guard tooling is retired in favor of normal BMAD planning reviews, story specs, and GitHub PR approval. The row is closed `done` by supersession.

### Story 9.4: Stable Clause Ledger And All-Clauses Validator

As a Product owner,
I want PRD §7.1's stable clauses mirrored in `epics.md` with one primary slice and an evidence identity each, checked by an all-clauses-required validator,
So that no parent requirement closes on a status label or on a partial set of clauses.

**Requirements coverage:** Primary OR7 and gate G-CLAUSE; supporting SM2.

**Architecture constraints:** None new.

**Dependencies:** The G-CLAUSE owner records the corrective scope, authorized subject and evidence in the Story 9.4 spec under AD-12 and PRD §0. The clause owners assigned by `sprint-change-proposal-2026-10-07.md` (FR12-C2 to 2.14; FR12-C3 and FR12-C4 to 2.15; FR36-C3 to 3.19; FR36-C4 and FR36-C5 to 3.20; NFR17-C5 to 7.21) are present in `epics.md`.

**Acceptance Criteria:**

**Given** PRD §7.1
**When** the story completes
**Then** `epics.md` contains a Stable Clause Ledger listing every clause ID with exactly one primary slice and an evidence-identity field that reads `pending` until passing evidence exists
**And** each clause's primary story declares the same clause as PRD §7.1 and the epic ledger, including all five FR7 clauses. Check FR12 and FR36 against those ledgers. Check FR15’s six slices against PRD §11.1 and the epic FR15 completion rule.

**Given** the validator command bound by this story
**When** it runs
**Then** it rejects missing, duplicate, unknown, or unassigned clauses, any divergence between the ledger and PRD §7.1, and any parent requirement recorded as closed while one of its clauses lacks passing content-bound evidence
**And** it rejects closure that rests on a story status alone.

**Given** the current baseline
**When** the validator first runs on `main`
**Then** it reports FAIL and lists every clause without passing evidence
**And** the story closes on that truthful result.

**Given** the validator's rejection paths and CI
**When** its tests and workflow run
**Then** each rejection is proven by a negative fixture observed failing beside a positive control
**And** the workflow follows the Epic 9 truthful-FAIL CI rule.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md`.

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md); custom `G-CLAUSE` Python all-clauses validator tooling is retired in favor of story specs, tests, CI, and GitHub PR review. The row is closed `done` by supersession.

### Story 9.5: Phase 4 MVP Coverage Manifest And Validator

As a Product owner,
I want one manifest that enumerates every Phase 4 MVP requirement, clause, and metric denominator with its owner, lifecycle, evidence, and blocking gate,
So that MVP completion and readiness are computed rather than asserted.

**Requirements coverage:** Primary OR27 and gate G-MVP-COVERAGE; supporting OR17, SM9, SM10, and SM12.

**Architecture constraints:** None new.

**Dependencies:** Story 9.4 supplies the clause inventory. Story 9.2 supplies the Assurance Control. The gate owner records any scoped corrective authorization in the Story 9.5 spec under AD-12 and PRD §0.

**Acceptance Criteria:**

**Given** the machine-readable MVP coverage manifest generated for the baseline in CI
**When** CI runs `python3 tools/validate-phase-4-mvp-coverage.py <manifest>` and Story 9.5 records the exact command, source and subject identities, manifest digest, pass/fail counts, result and CI run link in its Verification section
**Then** the manifest enumerates FR1-FR36, NFR1-NFR18, every stable §7.1 clause, and the `interactive_ui_hosts`, `nfr1_surfaces`, and `high_tier_evidence_cases` inventories
**And** each entry binds its primary owner, lifecycle state, exact evidence digest, validator command and result, approval, and the mandatory gate that blocks it when not passed.

**Given** the validator
**When** it evaluates the manifest
**Then** it rejects omissions, duplicate ownership, `done` unsupported by passing evidence, stale identities, unapproved or failed evidence, incomplete metric inventories, and `N/A` for any MVP ID
**And** it rejects any FR37 or NFR19 entry counted toward the MVP.

**Given** the complete `nfr1_surfaces` inventory
**When** the validator computes SM10
**Then** it reports protected MVP production surfaces with passing bound denial tests divided by all protected MVP production surfaces, counting each surface once
**And** it verifies the metadata and support-safe response for each claimed anonymous exception, requires a scope reason for every excluded UI surface, and omits both groups from the fraction. Unclassified entries, unexpected anonymous exceptions and failing exception checks fail validation.

**Given** the current baseline
**When** the validator first runs on `main`
**Then** it reports FAIL with every open requirement, clause, and gate
**And** the story closes on that truthful result.

**Given** a manifest digest offered for approval
**When** the approval is recorded
**Then** it uses the Story 9.2 Assurance Control and carries the computed label, `single-maintainer-attested` while the registry names one human
**And** each rejection path is proven by a negative fixture beside a positive control, and the workflow follows the Epic 9 truthful-FAIL CI rule.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md`.

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md); custom `G-MVP-COVERAGE` CI manifest and Python validator tooling is retired while FR1–FR36, NFR1–NFR18, and §7.1 clauses remain in scope via story specs, `sprint-status.yaml`, and CI. The row is closed `done` by supersession.
