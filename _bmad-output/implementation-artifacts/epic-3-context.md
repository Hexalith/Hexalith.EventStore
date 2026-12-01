# Epic 3 Context: Maintainers Can Release Reproducible, Verifiable Artifacts

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

Make EventStore builds, tests, packaging, publication, and verification reproducible independently of local checkout state. Prove exact package and deployed-runtime lineage, reject invalid candidates without granting authority, remove non-permissive license dependencies from release packages, and maintain separate release, production-promotion, and consumer-removal authority.

## Stories

- Story 3.1: Re-Tier Live-Sidecar Tests from the Release Gate
- Story 3.2: Harden DAPR ETag Timeout for Integration Conditions
- Story 3.3: References-Based Submodule Layout
- Story 3.4: Aspire Security Resource Naming
- Story 3.5: Shared Package Catalog and Source/Package Reference Modes
- Story 3.6: Manifest-Driven Release Packaging
- Story 3.7: Shared Workflow Caller Migration
- Story 3.8: Workflow Reference and Validation Safety
- Story 3.9: Supply-Chain Publishing Backlog
- Story 3.10: Generated API DAPR/Aspire Smoke Preflight
- Story 3.11: Validated Central Package Catalog Refresh
- Story 3.12: Multi-Platform EventStore Container Publishing Correction
- Story 3.13: v3.94.1 Deployed Runtime Evidence Disposition
- Story 3.14: Corrective OCI Provenance Release
- Story 3.15: Corrected Deployed Runtime Parity Closure
- Story 3.16: Latest-Compatible Dependency And Root Submodule Refresh
- Story 3.17: Dapr Boundary Inventory And Enforcement
- Story 3.18: Public-Surface Compatibility Baseline And Release Gate
- Story 3.19: Publication Authority Record And Canonical Production Profile
- Story 3.20: Consumer-Removal Authority Manifest And Validator
- Story 3.21: Production DAPR Runtime Pin And Durable Broker Qualification
- Story 3.22: Bounded Qualification Evidence Production And Admission
- Story 3.23: Retire Bulky Qualification Evidence
- Story 3.24: Replace MediatR Pipeline In EventStore Server And Gateway

## Requirements & Constraints

- Separate deterministic release tests from dedicated live-sidecar coverage. Assert persisted end-state through Dapr or owning actor boundaries; classify environment blockers separately from product failures.
- Source references require explicit opt-in (`UseHexalithProjectReferences=true`) and available root-declared `references/` sources. Package mode is the universal default; CI and publication use package references and Release outputs. `Hexalith.Builds` owns shared dependency, tool, and runtime pins; validate coupled updates with representative package-only consumers.
- Package publication follows one 14-package manifest (`tools/release-packages.json`) and excludes submodule packages. Public source/binary, generated, wire, and package surfaces require checked baselines; incompatible changes require an approved SemVer-major proposal.
- Replace `MediatR` (`15.0.0`, RPL-1.5 / commercial) across EventStore host, Gateway, and Server with a lightweight EventStore-owned request pipeline preserving exact behavior ordering (`LoggingBehavior` → `ValidationBehavior` → `AuthorizationBehavior` → `RouteCatalogEligibilityBehavior` → handler), leaving zero `MediatR` references in release packages and classifying public-API removal as SemVer-major.
- Containers use immutable OCI indexes with exactly Linux `amd64` and `arm64` manifests. Failed releases, including `v3.94.1`, remain immutable rejected evidence; only a later conforming version supplies correction.
- Proof is repository tests plus CI, recorded with commands, counts, commit SHA, and CI run links in the owning story or spec. Evidence folders are ignored scratch; committed evidence and files over 1 MiB are rejected outside explicit allowlists. Stories 3.22 and 3.23 are superseded; custom Phase 4 seal workflows are retired in favor of merged GitHub PRs, required exact-SHA green CI, and explicit maintainer approval (independent peer review once two or more human maintainers exist).

## Technical Decisions

Publication advances one immutable subject strictly through `built` → `evidence-candidate-published` → `evidence-validated` → `release-available` → `production-promoted`, verified via merged PR, passing exact-SHA CI, and maintainer approval. Records bind exact immutable subjects, predecessors, source/artifact identities, validator result, issuance, expiry, revocation, and invalidation. Reject skipped, duplicate, unknown, or mismatched records; any subject change restarts at `built`. EventStore's qualified server/package subject and Platform's composed `platform/eventstore` image have separate issuers and chains; existing receipts never transfer.

Platform supplies complete value-free resolved production-profile bytes accepted at the sole `deploy/dapr/production-profile.yaml` slot. Validation hashes retained canonical bytes and rejects absent, partial, unknown, or self-only inventories. The profile binds actual apps, per-app PostgreSQL actor-state targets, Kafka TLS endpoints (rejecting deferred RabbitMQ/Redis brokers), immutable Dapr runtime (`1.19.2`) and CLI/SDK (`1.19.1`), activated catalogs, provider-neutral OIDC workload issuer, OpenBao secrets contract, Path C1 append protection (PostgreSQL trigger, `StateRevision`, DB role separation), restore posture, and rendered deployment. Templates and development manifests supply no authority; the evaluator checks adopted AD-26 status.

Kafka (`pubsub.kafka/v1`) is the adopted MVP durable broker target; RabbitMQ is deferred. Historical `diagnosticVersion: 1` locks, Candidate-02 (`20/24`, technical FAIL), and prior rotation records remain immutable. Versioned Kafka-only Phase A qualification (`diagnosticVersion: 2`, 12 vectors on stock Kafka `4.3.1` and Dapr `1.19.2`) binds three admission decisions: dynamic `min.insync.replicas=2` (`NOT_ENOUGH_REPLICAS`) attributable pressure rejection with zero acknowledged loss, write recovery, and separate bounded paused-broker cancellation; dedicated live old-publisher rotation with pre-rotation timing control, distinct process/port/cert/KV generations, attributable Dapr denial, untruncated stock broker `StandardAuthorizerData` `DENY` audit witness, zero stale effects, and positive new-generation control (cold-cert revocation deferred to Phase B Kubernetes rehearsal); and alignment across EventStore, Platform, and CiCd on tagged `Hexalith.Builds` `v6.12.2` with durable offline CLI/publication hash verification before authoring the Kafka-only lock. Hosted execution and promotion retain separate gates.

EventStore owns backend-neutral requirements, contracts, reusable Dapr-path assertions, and result evaluation; Platform owns composition, provider config, Kubernetes rehearsal, and restore; Builds owns shared publishers, validators, catalogs, and tools. Application infrastructure uses qualified Dapr interfaces or narrow accepted exceptions (SignalR Redis backplane, payload crypto, PostgreSQL Path C1 trigger; drifted pins must be re-verified). Repository AppHosts and provider diagnostics never establish production conformance. Runtime minor upgrades require security, broker, persistence, scheduler/placement, restore, compatibility, and append-protection re-proof.

## UX & Interaction Patterns

Existing authorized Topology detail may display approved release identity, exact publication stage, and verification status as read-only information. Missing verification stays `Unknown` and non-authorizing. Exclude credentials and raw attestations; a tag never proves deployment.

## Cross-Story Dependencies

- Stories 3.13–3.15 separate rejected disposition, corrective publication, and bounded runtime parity (`evidence-validated` only); publication and consumer-removal authority remain separate.
- Story 3.19 builds before issuance prerequisites close; issuance requires adopted AD-26, exact-subject PR/CI/maintainer approval, 3.15 parity, 5.7 components/DB role isolation, 3.21 Dapr `1.19.2` + 12/12 Kafka qualification + Platform 4.17 Kubernetes rehearsal, 4.16 Path C1 append protection, 7.22 restore posture, 5.13 activated catalogs, production OIDC issuer, and Builds-owned `ReleaseEvidenceCodec` at the pinned gitlink.
- Story 3.20 consumes promoted profile authority and per-consumer owner receipts; every root-declared or referenced consumer is enumerated, and a proposed removal cannot be `N/A`.
- Story 3.24 coordinates its SemVer-major `MediatR` public-API removal classification and migration notes with Story 3.18 before release publication, plus optional `Hexalith.Builds` catalog cleanup.
