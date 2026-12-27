---
type: epic
title: Domains Can Opt Into Portable Payload Protection - Post-MVP
parent: initiative-eventstore
covers:
- R33
- R37
- R38
- R39
- R40
- R41
- R44
- R45
- R46
- R48
- R49
- R53
- R54
- R56
sources:
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/archive-v6/epics.md
- _bmad-output/initiative-eventstore/initiative-eventstore.md
companions:
- _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md
- _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml
- _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md
- _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md
status: in-progress
---

# Domains Can Opt Into Portable Payload Protection - Post-MVP

## Description

Domain modules can opt into an EventStore-owned, provider-neutral payload-protection engine with stable formats, production backend proof, compatibility, release provenance, and rollback evidence.

## Outcome

Domain modules can opt into an EventStore-owned, provider-neutral payload-protection engine with stable formats, production backend proof, compatibility, release provenance, and rollback evidence.

The proposed retained-provider work qualifies cold command replay (F2) and named delivery (F3) together for the Parties erasure worker. It remains disabled pending independent owner decisions.

## Boundaries

R1–R12 retain their approved meaning. R13–R27 describe conditional work under proposed AD-37 and contract 1.0.0 only. R13–R21 and R26–R27 extend parent R37/R56 under the existing security, integrity and release requirements. R14 and R22–R25 also consume parent R33/R45. No change to MVP, shared-engine activation, key operations, migration, production rollout, publication, G5 or consumer acceptance follows.

## Requirements

R1 (parent R37 / FR37): EventStore must provide an optional shared payload-protection engine package built on `IEventPayloadProtectionService` and the existing provider-neutral metadata, outcome, workflow, and redaction contracts. The engine must implement the approved `pdenc-v2` format and byte-stable authenticated-data contract, preserve `json+pdenc-v1`, `json-redacted`, legacy-unprotected, and snapshot read compatibility, expose `IPersonalDataPolicy` and `IErasureStateProvider` extension seams, supply reusable key-lifecycle and resilience mechanics behind shared contracts, include at least one integration-proven production backend accessed through a suitable Dapr cryptography component; any operation unavailable through Dapr requires a documented, narrowly scoped architecture exception under PRD §8.4 while preserving the approved durable formats, custody, typed failure, and rollback contracts, and produce EventStore-owner plus Parties dual-provider parity and rollback evidence before G5 is available.
R2 (parent R38 / NFR1): Security must fail closed for public, internal, domain-service, projection-notification, and admin surfaces; no endpoint may rely only on network posture or caller-supplied admin flags. The only anonymous exceptions are the health/liveness/readiness probe endpoints (`/health`, `/alive`, `/ready`), which are explicitly pinned `AllowAnonymous` and support-safe (AD-16), and, on interactive UI hosts only, an enumerated set of static framework assets and authentication-protocol callback endpoints that carry no tenant, operational, or user data, each explicitly pinned `AllowAnonymous`, support-safe, and enumerated by endpoint-metadata tests (AD-16); the fail-closed default is never weakened to reach either exception.
R3 (parent R39 / NFR2): Tenant isolation must be preserved across state keys, actor IDs, topics, admin queries, generated REST APIs, SignalR groups, and deployment configuration. Every tenant-scoped request and `eventstore:tenant` grant must resolve exactly one explicit tenant through the shared canonicalizer, which performs invariant lowercase case normalization before comparison and authorization, then validates the 1-64-character grammar `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Mixed-case input is accepted only when this normalization yields the same single grammar-valid and authorized tenant. Missing, duplicate, conflicting-after-normalization, grammar-invalid, unauthorized, and reserved `system` tenant values must be rejected before routing, state access, status lookup, or resource-existence disclosure. Whitespace or other characters are not trimmed or repaired. Tenant provisioning must reject the reserved name `system` after normalization. Platform-wide operations use a distinct authenticated platform-operation scope; they must not synthesize a tenant.
R4 (parent R40 / NFR3): Authentication must fail closed on signing-key posture in every externally reachable or JWT-binding host, including the EventStore gateway, Admin Server Host, Sample API, Tenants API, generated-host fixtures, and every future host that binds the platform JWT capability. Each host must consume the same shared, versioned JWT contract and expose evidence of its contract fingerprint; a hand-written subset is nonconforming. Production must always reject symmetric-key mode, including when `AllowInsecureSymmetricKey` is enabled; the break-glass option admits symmetric mode only in environments that are neither Development nor Production. Authority/OIDC discovery must require HTTPS metadata outside Development. `AllowedAlgorithms` must be a nonempty, explicitly configured allowlist with no implicit default: asymmetric mode accepts only the approved RS256/RS384/RS512, PS256/PS384/PS512, and ES256/ES384/ES512 set, and Development or break-glass symmetric mode accepts only HS256. Issuer, audience, signature, and lifetime validation remain mandatory in every mode, with clock skew fixed at 60 seconds. Role and tenant validation also remain mandatory in every mode and are owned by NFR1 and NFR2. Story 5.3 evidence alone covers only its bound hosts and cannot establish Tenants, generated-host, or future-host conformance.
R5 (parent R41 / NFR4): No committed configuration, including clearly named Development configuration, may contain a forgeable administrator signing key, username, password, credential, bearer token, decoded JWT payload, or other operational secret. Development and test credentials are injected only through this closed list of channels - .NET user-secrets, environment variables, runtime-generated test fixtures, and the Aspire AppHost parameter/secret mechanism - and cannot be loaded as a non-Development fallback. Adding a channel to this list requires a proposal.
R6 (parent R44 / NFR7): Event persistence and command processing must prevent silent data loss across five classes: (a) staged-state flush loss; (b) stale pipeline records; (c) append races; (d) committed-but-unpublished events; and (e) duplicate side effects across reservation, admission fencing, execution, recovery, expiry, compaction, restart, and concurrent hosts. A consumed idempotency key must never admit fresh execution when its replay result expires or its stored state becomes unreadable. A loss class is delivered only when an implemented guard or recovery prevents the loss within the supported operating envelope and production-path evidence proves that the guard or recovery prevents the loss. An out-of-scope declaration, deferral record, or test that merely observes the loss never satisfies NFR7 or SM11. The Story 4.11 current fence is an internal admission capability and must never be presented as class (c) provider-level append fencing or write-once storage.
R7 (parent R46 / NFR9): Release behavior must be reproducible and independent of local submodule checkout state; Release builds must use package references for external Hexalith libraries unless intentionally overridden.
R8 (parent R48 / NFR11): Package publishing must be manifest-driven and must not publish submodule packages or packages outside the EventStore release inventory.
R9 (parent R49 / NFR12): Backward compatibility is inventory-backed across all released public surfaces: .NET source and binary APIs and abstractions; generator attributes, diagnostics, generated source, OpenAPI, REST routes, status and metadata headers, and Problem Details codes; gateway and domain-service endpoints; event, command, query, and result envelopes and serialization formats; DAPR methods, topics, and CloudEvent wire contracts; and NuGet package identities, assets, dependencies, and target-framework compatibility. Additive changes require compatible baseline evidence; deprecations require a documented replacement and migration path; removals or incompatible source, binary, route, wire, serialization, or package changes require an approved breaking-change proposal and SemVer-major release. Release must fail unless API and wire baselines plus representative package-only consumers pass against the manifest-governed inventory. The SignalR signal-only contract, existing generic gateway APIs, and FR37 read formats remain protected members of this larger set rather than its boundary.
R10 (parent R53 / NFR16): Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.
R11 (parent R54 / NFR17): Operational hardening must use the canonical DAPR `openbao` component for production operational and application secrets. Dependent DAPR components must use `secretKeyRef` with `auth.secretStore: openbao`; application code must use the DAPR Secrets API; and per-application access must be default-deny. OpenBao bootstrap credentials are platform inputs and may use Kubernetes Secrets only when no approved mounted or projected mechanism is available. A separately approved FR37 payload-protection profile may use dedicated, versioned Kubernetes Secrets through crypto.dapr.kubernetes.secrets/v1 for software KEK custody. Application code accesses cryptographic operations through Dapr and never retrieves those private keys. This exception does not move ordinary operational/application secrets, tokens or unrelated internal-proof keys out of OpenBao. Operational hardening must also support DAPR app-health checks and readiness-tagged health checks; the resiliency policy set defined in `deploy/dapr/resiliency.yaml` - retries `defaultRetry`, `pubsubRetryOutbound`, `pubsubRetryInbound`; timeouts `daprSidecar`, `pubsubTimeout`, `subscriberTimeout`; circuit breakers `defaultBreaker`, `pubsubBreaker` - applied to the `eventstore` app and the `pubsub` and `statestore` components; immutable image tags; and documented crypto-shred boundaries.
R12 (parent R56 / NFR19): Payload protection must fail closed and preserve byte-stable, versioned cryptographic semantics. Deleted, missing, denied, unavailable, malformed, tampered, and opaque states must remain bounded typed outcomes. Key material must be zeroed as soon as it is no longer needed and before its buffer leaves the scope that decrypted or derived it, proven by a test that inspects the buffer after disposal; caches must be invalidated on lifecycle changes; development-only backends must not start as production proof; and rollout, historical reads, downgrade, and rollback after writing the newest format must be integration-tested.

R13 (proposed AD-37): IF either proposal or its authority changes, THEN EventStore shall withhold dependent implementation pending renewed owner decisions.
R14 (proposed AD-37): Before implementation, EventStore shall require independently verified protection and projection supplements covering the proposed cost exception.
R15 (proposed AD-37): WHEN a host enrolls a domain, the server shall restrict eligibility to an authenticated matching fleet binding.
R16 (proposed AD-37): IF a storage client lacks the approved protocol, THEN the store owner shall deny access to the upgraded store.
R17 (proposed AD-37): Before loss, the actor shall establish eligibility from the entire authenticated persisted stream.
R18 (proposed AD-37): IF destruction authority is uncertain, THEN the owners shall retain the strongest durable fence.
R19 (proposed AD-37): WHEN independent destruction proof holds, EventStore shall admit only the committed field substitutions for the two private purposes.
R20 (proposed AD-37): WHEN a bound cold command arrives, the actor shall fold one complete verified history through the selected production reader.
R21 (proposed AD-37): WHEN a lifecycle append succeeds, the actor shall preserve exactly one committed result with recoverable downstream work.
R22 (proposed AD-37): Before named delivery, EventStore shall reconcile the route’s original and verified prefixes against the same immutable source.
R23 (proposed AD-37): IF durable effect proof is incomplete, THEN the projection owner shall withhold checkpoint advancement.
R24 (proposed AD-37): WHILE any route remains unresolved, EventStore shall retain recoverable delivery work under its original identity.
R25 (proposed AD-37): WHEN a verified rebuild becomes visible, the selected generation shall equal canonical replay from zero.
R26 (proposed AD-37): IF isolation, privacy or restore evidence fails on any participant, THEN EventStore shall withhold qualification.
R27 (proposed AD-37): Before handoff as a qualified candidate, EventStore shall prove both production paths together on one exact package set.

## Done when

- The mapped requirements and each executable story acceptance criterion in the source epic are satisfied under the existing verification and approval rules.

- For the proposed scope, require all six handoff criteria and five regression rows on one candidate with zero skips, SM10 denial coverage on every affected protected surface, all five SM11 losses prevented and SM12 persisted evidence in every high-tier case. Keep SM7 and initiative-wide credit separate.

## References

- Parent — _bmad-output/initiative-eventstore/initiative-eventstore.md
- Accepted planning scope — _bmad-output/initiative-eventstore/archive-v6/epics.md, Epic 8

- Proposed design — [arch-epic-post-shred-replay.md](arch-epic-post-shred-replay/arch-epic-post-shred-replay.md)
- Private contract — [1.0.0](arch-epic-post-shred-replay/contract.yaml)
- Approval and predecessor gates — [decision register](verified-replay-decisions.md)
- Acceptance and handoff — [coverage matrix](verified-replay-coverage.md)

## Notes

- Source conflict: The approved read stop, omitted-engine default and writer 2 cost rules exclude the proposed exceptions. The contract omits two AC1 checks present in the proposal.
- Decision: 2026-12-27 — Preserve existing authority. Require the union of tests for planning. Stories 8.13–8.14 own detached reconciliation and approval before any dependent implementation. Linking final design files records planning inputs only.
- Decision: 2026-12-27 — Serialize 8.15–8.28 because they share binding, actor state, SDK admission and delivery rows. Prove the reversible cut before custody, then one source through cold commit and named recovery before isolation and joint qualification. Preserve all earlier plans. Require the completed 8.7 server packet before 8.8 packaging in its separate engine sequence.
