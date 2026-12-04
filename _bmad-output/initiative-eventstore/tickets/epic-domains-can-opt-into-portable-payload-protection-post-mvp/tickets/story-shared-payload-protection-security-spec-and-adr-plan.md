---
baseline_commit: 76f122332216cc5d9b44a421bdbed3ab20d35f5e
created: 2026-07-16
story_id: '8.1'
story_key: 8-1-shared-payload-protection-security-spec-and-adr
epic: Epic 8 - Shared Payload Protection
requirements:
- FR37
- NFR19
story_type: security-architecture-specification-gate
status: done
creation_note: Ultimate context engine analysis completed - comprehensive developer guide created
source_files:
- _bmad-output/initiative-eventstore/archive-v6/epics.md
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
- _bmad-output/initiative-eventstore/ux.md
- _bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-16.md
- _bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-01.md
- _bmad-output/initiative-eventstore/archive-v6/planning/story-id-migration-2026-08-01.md
- _bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml
- docs/guides/payload-protection-and-crypto-shredding.md
- src/Hexalith.EventStore.Contracts/Security/IEventPayloadProtectionService.cs
- src/Hexalith.EventStore.Contracts/Security/EventStorePayloadProtectionMetadata.cs
- src/Hexalith.EventStore.Contracts/Security/EventStorePayloadProtectionMetadataCarrier.cs
- src/Hexalith.EventStore.Contracts/Security/UnreadableProtectedDataReason.cs
- src/Hexalith.EventStore.Contracts/Security/ProtectedDataReadabilityDecision.cs
- src/Hexalith.EventStore.Contracts/Security/ProtectedDataReadabilityDecisionFactory.cs
- src/Hexalith.EventStore.Contracts/Security/CryptoShreddingWorkflowIdentity.cs
- src/Hexalith.EventStore.Contracts/Security/CryptoShreddingWorkflowTransitions.cs
- src/Hexalith.EventStore.Contracts/Security/RestoredBackupAdmissionTransitions.cs
- src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs
- src/Hexalith.EventStore.Server/Diagnostics/ProtectedDataDiagnosticRedactor.cs
- src/Hexalith.EventStore.Server/Events/EventPersister.cs
- src/Hexalith.EventStore.Server/Events/EventPublisher.cs
- src/Hexalith.EventStore.Server/Events/SnapshotManager.cs
- src/Hexalith.EventStore.Testing/Security/ProtectedDataLeakSentinel.cs
- tools/release-packages.json
ticket: 1
type: feature
v6_key: 8-1-shared-payload-protection-security-spec-and-adr
---

# Story 8.1: Shared Payload-Protection Security Spec And ADR

Status: done

<!-- Note: Story 8.1 was reopened on 2026-09-13 because Story 8.2 preflight found missing exact
     signatures. Replacement digest de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e
     received content-bound approval as AR-20260913-01; Story 8.2 is authorized and Stories
     8.2 completion and Story 8.3 authorization were then approved as AR-20260914-01.
     Story 8.3 remains in progress; later stories retain their predecessor gates. -->

## Story

As a platform security owner,
I want the shared payload-protection ownership and durable security contract approved before implementation,
so that the engine cannot make story-local choices that strand persisted history or weaken key custody.

## Current Authority Reconciliation — 2026-10-05

Story 8.1 remains done as a specification/authorization artifact. The unchanged shared authority is approved-authorized at normative SHA-256 `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e` and full-file SHA-256 `542f0b6e4ebe24c02a403ed7af511a03d1a4b6ef5c83b789254fbb055a563c82`. `AR-20260913-01` approves that replacement; `AR-20260914-01` approves Story 8.2 and authorizes Story 8.3. Story 8.3 remains in progress under its frozen specification and existing constructibility approvals; no successor/G5 completion follows. The earlier approval, reproduction results, reopening history, and task records below remain evidence for their original bytes. This wrapper is separate from the shared authority’s hash bindings.

The [Dapr amendment](../../../../implementation-artifacts/spec-shared-payload-protection-dapr-amendment-2026-10-05.md) is a detached draft/unapproved proposal for §§5/11/16 and PF-01. Policy approval authorizes drafting/qualification planning only. It approves no new crypto bytes, adapter, package, provider exception, provisioning, or repinned evidence.

## Story Context

This is a **security/architecture specification gate**, not a runtime implementation story. It creates one authoritative decision artifact at `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md`. That file must carry the specification, ADR decisions, threat model, deterministic vectors, migration/rollback contract, approval evidence, and the explicit decision whether Story 8.2 is authorized.

Epic 8 is committed post-MVP work. It does not block the Phase 4 MVP, but Story 8.11 blocks Parties Story 8.7. Story 1.20 is projection/query parity for Parties Story 8.6 only; it neither blocks nor authorizes payload-protection G5. Historical Stories 22.7a-d delivered provider-neutral hooks, metadata, typed unreadable outcomes, workflow/restore contracts, and no-leak behavior—not an encryption engine, `pdenc-v2`, policy seams, reusable key mechanics, or a production backend.

AD-23 has already settled the ownership boundary:

- EventStore owns the optional engine, durable format/AAD authority, backward readers, reusable key mechanics, backend abstraction/conformance, goldens, release provenance, and G5 proof.
- Providers/operators own production root-key and KEK custody, credentials, KMS/HSM/secret-store operation, availability, and environment policy.
- Parties retains legal/retention policy, erasure orchestration semantics, certificates/reports, Art.20/Art.30 behavior, and UX/copy unless a later approved ADR moves a named concern.

The July 16 planning approval did **not** approve this security specification, authorize Story 8.2, change the current 14-package release inventory, provision a provider, modify Parties, or permit deletion of its rollback path.

## Acceptance Criteria

### AC1 — Ownership, package, and dependency boundaries are approved

**Given** the EventStore-owned optional engine is proposed

**When** the security specification is approved

**Then** it fixes package and dependency boundaries, backend ownership, operator custody, Parties-retained policy, and whether an ADR-selected adapter requires a companion package

**And** it does not treat an interface-only or development backend as production.

### AC2 — The durable `pdenc-v2` wire contract is test-vector ready

**Given** `pdenc-v2` will persist durable data

**When** the wire contract is frozen

**Then** the canonical envelope, AES-GCM parameters, nonce/tag representation, algorithm identifiers, byte-stable AAD encoding, canonical property-path encoding, and format/version rules are test-vector ready

**And** AAD binds tenant, domain, aggregate, event or snapshot type, property path, key version, and format, or records the explicitly approved equivalent.

### AC3 — Historical compatibility, rollout, downgrade, and rollback are exact

**Given** historical data must remain usable

**When** compatibility is specified

**Then** `json+pdenc-v1`, `json-redacted`, legacy-unprotected, current Story 22.7 metadata, and snapshot reads have explicit routing and typed failure behavior

**And** rollout, mixed history, downgrade, and rollback-after-v2-write policies are defined.

### AC4 — Policy and key-lifecycle contracts are frozen

**Given** policy and key lifecycle are shared

**When** contracts are frozen

**Then** `IPersonalDataPolicy`, `IErasureStateProvider`, policy discovery including `PersonalDataAttribute` or an approved equivalent, key paths, state keys, actor/reminder names, metric names, audit fields, and versioning rules are exact

**And** storage, wrapping, rotation, retry, circuit breaking, cache invalidation, and key zeroing responsibilities are assigned.

### AC5 — A real production backend and its restrictions are selected

**Given** a production backend is required

**When** backend selection and restrictions are approved

**Then** at least one non-development adapter, its integration environment, credentials/custody boundary, failure taxonomy, and conformance evidence are named

**And** LocalDev/in-memory startup restrictions outside Development are explicit.

### AC6 — Threat model, misuse cases, vectors, and no-leak boundaries are complete

**Given** the security review evaluates misuse and failure

**When** the threat model and test vectors are inspected

**Then** cross-tenant/cross-aggregate substitution, nonce reuse, path ambiguity, metadata tampering, malformed/oversized envelopes, key deletion, provider denial/unavailability, cache staleness, downgrade, and rollback are covered

**And** no-leak boundaries include logs, traces, metrics, exceptions, ProblemDetails, evidence, exports, processing records, certificates, and reports.

### AC7 — The exact approved artifact gates Story 8.2

**Given** Story 8.1 completes

**When** its output is recorded

**Then** the exact path is `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md`

**And** it records approvers, date, accepted scope, rejected alternatives, open decisions, threat model, test vectors, migration posture, and explicit authorization for Story 8.2 to start.

## Tasks / Subtasks

- [x] **Task 1 — Establish the authoritative baseline and traceability (AC1-AC7).**
  - [x] Create `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md`; keep the ADR and specification in this one required authority rather than inventing a second mandatory output path.
  - [x] Crosswalk FR37, NFR19, AD-23, every AC, and the July 16 ownership decision to named specification sections and verification evidence.
  - [x] Inventory the existing Story 22.7 contracts and all protect/unprotect persist, publish, rehydrate, projection, stream-read, admin, snapshot, restore, audit, and no-leak paths before proposing additive APIs.
  - [x] Obtain and record the exact Parties repository SHA/artifact identities used to specify `json+pdenc-v1`, `json-redacted`, Parties-local policy/provider behavior, `IPersonalDataPolicy`, `IErasureStateProvider`, and `PersonalDataAttribute` or equivalents. `Hexalith.Parties` is not a root-declared submodule here; absent exact consumer evidence is a blocking open decision, not permission to infer its contract.
  - [x] Verify time-sensitive cryptography and selected-provider facts against official sources; record each source URL, retrieval date, applicable revision/API/SDK version, and supersession status. Reverification before Story 8.2 is a mandatory preflight.

- [x] **Task 2 — Freeze ownership and package architecture (AC1).**
  - [x] Record a responsibility matrix for EventStore, the production provider/operator, Parties, Security, Operations, Release, and Test ownership.
  - [x] Freeze `Hexalith.EventStore.PayloadProtection` as the optional engine boundary, its dependency direction, public-contract ownership, DI/options surface, and explicit opt-in behavior.
  - [x] Decide and justify whether the selected production adapter belongs in the engine package or an exact companion package; record package IDs, target framework, dependency constraints, and future manifest count.
  - [x] Preserve the current no-op provider as the default. Do not let package installation or host registration silently enable encryption or make a development provider production-valid.
  - [x] Freeze a mode/environment matrix that separately covers disabled/no-op, enabled/development provider, enabled/missing or invalid backend, and enabled/approved production adapter behavior.

- [x] **Task 3 — Freeze the canonical `pdenc-v2` wire contract (AC2).**
  - [x] Specify the complete envelope grammar: magic/discriminator, version, algorithm IDs, field order, field types, length widths/endianness, byte/string encoding, null/empty rules, nonce, tag, ciphertext, wrapped-DEK/key references, maximums, unknown-field behavior, and canonical textual encoding where applicable.
  - [x] Select and justify AES key size, the fixed AES-GCM nonce and tag sizes, the exact algorithm identifier, platform support/startup checks, and authenticated-decryption failure mapping.
  - [x] Select one nonce construction; define uniqueness across concurrent writers, processes, restarts, crashes, cloned instances, rotations, and per-key invocation budget. Encryption must fail before use when uniqueness or budget cannot be proved.
  - [x] Freeze AAD as bytes: schema/version, field identifiers/order, length encoding, UTF-8 and Unicode policy, case sensitivity, null/empty distinction, size limits, and the verified source of every bound value. Delimiter concatenation is forbidden.
  - [x] Freeze canonical property-path semantics, escaping, object/array handling, duplicate-name behavior, unresolved paths, Unicode normalization posture, and ambiguity rejection.
  - [x] Resolve whether `keyVersion` means a stable DEK identity/version or a KEK version. If KEK version is inner AAD, rewrap-only rotation is impossible without invalidating the tag; the chosen rewrap/re-encryption rule must be explicit.
  - [x] Define a constructive allowlist for durable metadata fields and their exact semantics; reject opaque extensions and include negative vectors for innocuously named, encoded, or obfuscated secret/provider data. Existing name/substring checks are defense in depth, not proof of safe content.
  - [x] Provide byte-level golden vectors with fixed test-only keys/nonces, exact AAD bytes/hex, plaintext, ciphertext, tag, envelope, machine-readable bytes/hashes, and independently reproducible verification instructions using at least two implementations/toolchains with exact versions and commands.

- [x] **Task 4 — Freeze compatibility and migration semantics (AC3).**
  - [x] Define a precedence/routing table across `json`, `json+pdenc-v1`, `json-redacted`, legacy missing metadata, current metadata v1, protected snapshots, `pdenc-v2`, mixed-version streams, unknown versions, malformed envelopes, and bytes/metadata disagreement.
  - [x] Map every unreadable condition to bounded existing typed outcomes or an explicitly versioned additive taxonomy; never parse provider exception text and never infer plaintext/unprotected state.
  - [x] Define dual-read/single-write rollout, when v2 writes begin, historical-read policy, optional migration/re-encryption posture, and behavior during partial rollout.
  - [x] Define downgrade compatibility and an exercised rollback after real v2 writes. Switching DI before any v2 write is not rollback evidence.
  - [x] Preserve restored-backup admission, irreversible workflow watermarks, quarantine/operator-decision behavior, and the rule that protected unreadable snapshots are retained rather than deleted.

- [x] **Task 5 — Freeze policy discovery and key lifecycle (AC4).**
  - [x] Specify exact namespaces, assemblies, signatures, result types, versioning, and discovery/precedence/error rules for `IPersonalDataPolicy`, `IErasureStateProvider`, and `PersonalDataAttribute` or the approved equivalent.
  - [x] Define protection granularity and deterministic selection for event properties and snapshot values without allowing domain-specific policy into EventStore.
  - [x] Freeze key hierarchy and identities (DEK/KEK/root key), key paths, state keys, key-reference/fingerprint rules, actor/reminder names if used, operation/idempotency IDs, audit fields, activity/meter/metric names, and low-cardinality tags.
  - [x] Keep durable opaque key IDs, provider version IDs, redacted display fingerprints, and the existing 16-character `KeyAliasFingerprint` distinct. The fingerprint is audit/idempotency correlation only and must never select, authorize, wrap, or locate a cryptographic key; define collision handling and migration semantics.
  - [x] Assign creation, generation, storage, wrapping/unwrapping, rotation/rewrap, invalidation/deletion, restoration, retry/reconciliation, audit, retention, and break-glass responsibility.
  - [x] Define bounded cache scope/TTL/size, lifecycle epoch/version, invalidation propagation, stale-entry behavior, concurrency, cancellation/failure cleanup, and proof that accepted deletion/denial cannot be bypassed by cache staleness.
  - [x] Define owned-buffer zeroing with mutable buffers and `finally` paths for success, failure, cancellation, rotation, and erasure. State its limit honestly: zeroing owned spans is not proof that the GC, provider, or process retains no copy.
  - [x] Define finite retry/time budgets, backoff/jitter, `Retry-After`, circuit-breaker behavior, and reconciliation for ambiguous lifecycle mutations. Never retry all failures or fall back to no-op/plaintext.

- [x] **Task 6 — Select and constrain a production backend (AC5).**
  - [x] Compare credible production adapters against custody, dependency, cryptographic-operation, outage, deletion/retention, local integration, release, and conformance needs; select one explicitly.
  - [x] Name the real resource/service type—not a generic brand—the key type/size, wrapping algorithm, API/SDK version policy, identity/RBAC permissions, network boundary, credentials/custody split, integration environment, and required failure injection.
  - [x] If Azure is selected, distinguish ordinary Key Vault from Managed HSM: they have different symmetric-key/wrapping capabilities. Reconcile soft-delete/purge-protection retention with claimed crypto-erasure and rollback semantics.
  - [x] Map unauthenticated, denied, missing/deleted, throttled, timeout/network/5xx, cancellation, and ambiguous mutation outcomes to exact retry/permanence behavior.
  - [x] Require startup validation based on `IHostEnvironment.IsDevelopment()`: disabled engine + no-op is allowed in every environment but is never production proof; enabled LocalDev/in-memory is allowed only in `Development`; enabled missing/invalid backend fails startup; enabled approved adapter validates production options/custody. Missing environment defaults to Production. Staging, Test, Production, and custom environments reject enabled development providers.
  - [x] Define real-service conformance evidence. An interface, mock, custom-provider sample, LocalDev/in-memory provider, or DAPR configuration shape cannot satisfy production proof.

- [x] **Task 7 — Complete the threat model, no-leak matrix, and vectors (AC6).**
  - [x] Model assets, actors, trust boundaries, attacker capabilities, abuse cases, mitigations, residual risks, owners, and verification for every AC6 threat.
  - [x] Add positive, negative, mutation, boundary, concurrency, crash/restart, lifecycle, provider-failure, cache, startup, mixed-history, downgrade, and post-v2-write rollback vectors described in Dev Notes.
  - [x] Require authenticated decryption to return plaintext or one bounded failure; no plaintext may be parsed, used, published, cached, or surfaced before authentication succeeds.
  - [x] Use constructive safe-output allowlists for logs, traces, metrics, exceptions, ProblemDetails, evidence, exports, Art.20/Art.30 processing records, certificates, and reports. Never serialize broadly and scrub afterward.
  - [x] Extend—not replace—the existing `ProtectedDataLeakSentinel`, metadata/outcome, readability-decision, and no-leak verification model in the future implementation plan.

- [x] **Task 8 — Define Stories 8.2-8.11 implementation and verification handoff (AC1-AC7).**
  - [x] Map each frozen decision to likely NEW/UPDATE source, test, package, topology, documentation, release, and consumer-proof artifacts without editing them in Story 8.1.
  - [x] Define owner goldens, real-backend integration, persisted-state evidence, package-only consumer validation, SBOM/provenance, Parties dual-provider tests, and post-v2-write rollback gates.
  - [x] Keep the future release inventory at 14 while Story 8.3 creates the non-packable core project and Story 8.6 creates the non-packable Azure adapter; require Story 8.8 to enable packing and change the manifest, inventory guidance/tests, metadata, SBOM/provenance, and package-only consumer checks atomically without modifying assistant entry-point files.
  - [x] Require every Story 8.2-8.11 task to cite the exact approved spec sections it implements and obey `8.2 -> 8.3 -> (8.4 and 8.5) -> 8.6 -> 8.7 -> 8.8 -> 8.9 -> 8.10 -> 8.11`.

- [x] **Task 9 — Record ADR disposition and approvals (AC7).**
  - [x] Record decision status, accepted scope, non-goals, rejected alternatives, limitations, migration posture, and every open decision with owner and blocking/non-blocking classification.
  - [x] Obtain named, dated approval from the Architect and Security Reviewer; obtain EventStore, Release, Operations, and Parties-maintainer approval for their boundaries. Do not invent names, dates, evidence, or approval.
  - [x] Bind every approval and authorization to the approved spec SHA-256, EventStore source SHA, authoritative-source revisions, and approval timestamp. Any spec-content or incorporated-fixture change invalidates all approvals and resets authorization to `not authorized` until re-review.
  - [x] Authorize Story 8.2 only when all durable-format, compatibility, backend, threat/vector, rollback, custody, and package decisions are closed and all mandatory approvals are recorded. Otherwise record `not authorized`, leave Story 8.1 non-`done`, and keep Story 8.2 blocked.

- [x] **Task 10 — Validate scope integrity and the completed gate (AC1-AC7).**
  - [x] Run an independent structure/traceability review, an independent security/threat-model review, independent vector reproduction, and approval-evidence validation; record reviewer identity, date, method, findings, and disposition.
  - [x] Require Story 8.2 preflight to recompute and match the approved spec/fixture digests and source identities before implementation starts; mismatch means `not authorized`. Each successor must then validate its immediate predecessor's evidence.
  - [x] Confirm Story 8.1 changed no runtime source, solution/project/package file, package manifest, DAPR/AppHost/deployment topology, provider resource, credential, Parties source, or persisted data.
  - [x] Confirm no engine/G5 availability claim was issued and the Parties local provider/DI rollback path remains retained.

### Review Findings

- [x] [Review][Patch] [High] Bind every protected envelope to the aggregate-local event or snapshot sequence through additive protect/unprotect context; freeze the sequence as an unsigned 64-bit AAD field so copied same-scope records fail authentication [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:409] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Authenticate a SHA-256 commitment over the complete count-prefixed, length-delimited, sorted canonical protected-path manifest in every wrapper's AAD so wrapper removal or plaintext substitution fails authentication [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:409] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Replace the CLR-derived snapshot type name with an explicit versioned `SnapshotTypeId` registry whose bounded durable identifiers are independent of assemblies and whose rename aliases resolve to one canonical ID [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:322] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Define `Pending` as always readable while blocking new protected writes, remove the nonexistent domain-policy read override, and require transition to `Invalidating` before reads are denied [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:735] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Make the exact serialized JSON plus its configured `JsonTypeInfo` metadata authoritative for policy traversal and attribute mapping; reject opaque custom-converter shapes unless an explicit policy supplies validated canonical JSON pointers [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:701] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Freeze the conservative traversal profile: depth 64, 65,536 total JSON nodes, 4,096 protected values, 16 MiB serialized payload, 8 MiB total selected plaintext, checked cumulative arithmetic, and periodic cancellation checks with exact maxima/max+1 vectors [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1347] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Define approved deployment generations with short-TTL per-instance capability leases and require current-generation capability admission before an instance receives traffic; freeze lease keys, schemas, renewal, expiry, retirement, and stale-instance rejection [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1217] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Split the tenant/domain fence into operator-set `ApprovedWriteMode`/approval epoch and monotonic `HighestWrittenFormat`; bind both CAS values to reservation and freeze first-write plus rollback transitions [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1217] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Assign non-packable core-project creation to Story 8.3 and non-packable Azure-adapter project creation to Story 8.6; reserve `IsPackable` enablement, package metadata, and the atomic 14-to-16 release transition for Story 8.8 [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1468] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Define serialized event input as caller-owned, require the engine to copy selected plaintext into owned mutable buffers, and require `EventPersister` to zero its input after receiving a distinct protected result; explicitly exclude unprotected aliases and managed CLR snapshot objects from the zeroing guarantee [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:148] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Split legacy writing into an approved pre-v2 `CompatibilityLegacy` mode and a post-v2 `RollbackLegacy` mode that requires named rollback approval while retaining v2 readers and the monotonic watermark [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:243] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Remove the unverifiable repeated-DEK detection promise and injected repeated-DEK rejection vector; retain fresh 256-bit CSPRNG DEKs, test observable ordinal/key-reference/reservation duplication, and record repeated RNG output as a catastrophic cryptographic-platform residual requiring explicit acceptance [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:488] — decision: option 1 selected 2026-08-01; applied 2026-08-01
- [x] [Review][Patch] [High] Apply the immutable v2 format maximum to reads and use `MaxProtectedValueBytes` only for new writes [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:245] — applied 2026-08-01
- [x] [Review][Patch] [High] Replace unrestricted erasure `ReasonCode` telemetry with a closed, bounded constructive mapping [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:681] — applied 2026-08-01
- [x] [Review][Patch] [High] Freeze canonical versioned value schemas for every durable index, lifecycle, fence, operation, lease, reconciliation, and audit record [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:792] — applied 2026-08-01
- [x] [Review][Patch] [Medium] Treat the state-store ETag as store metadata rather than a field required inside the initially created wrapped-DEK value [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:809] — applied 2026-08-01
- [x] [Review][Patch] [High] Make orphan cleanup safe against paused writers and define an executable no-reference proof before key deletion [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:824] — applied 2026-08-01
- [x] [Review][Patch] [Medium] Replace the contradictory Azure `include only/at least` operation check with one exact allowed-operation rule [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1028] — applied 2026-08-01
- [x] [Review][Patch] [High] Split transient managed-identity token acquisition failures from permanent authentication denial [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1077] — applied 2026-08-01
- [x] [Review][Patch] [High] Expand V001-V138 into exact named cases or machine-readable fixtures with deterministic inputs and expected outcomes [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:1429] — applied 2026-08-01
- [x] [Review][Patch] [Medium] Make normative digest markers unambiguous and publish an exact recomputation command [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:40] — applied 2026-08-01
- [x] [Review][Patch] [High] Add two independent G-001 reproducers that construct AAD, envelope, wrapper, and every recorded hash from atomic fields [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:599] — applied 2026-08-01
- [x] [Review][Patch] [Medium] Correct the story reference that says Azure is not selected despite the completed Azure Key Vault decision [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-shared-payload-protection-security-spec-and-adr-plan.md:362] — applied 2026-08-01
- [x] [Review][Patch] [High] Require exactly one authoritative erasure-state provider per protected domain and fail startup on zero or ambiguity [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:687] — applied 2026-08-01
- [x] [Review][Patch] [High] Reject negative or regressed lifecycle epochs before cache, lease, read, or write authorization [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:681] — applied 2026-08-01
- [x] [Review][Patch] [High] Include lifecycle and fence ETag comparisons in the reservation transaction to close the validation-to-create race [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:824] — applied 2026-08-01
- [x] [Review][Patch] [High] Define a complete KEK-version-to-scope/key inventory so rotation can prove every retained DEK was rewrapped [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:804] — applied 2026-08-01
- [x] [Review][Patch] [Medium] Replace the invalid semicolon-only `PersonalDataAttribute` class declaration with valid normative C# [_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md:629] — applied 2026-08-01
- [x] [Review][Defer] [Medium] Reconcile `epic-2: in-progress` with all listed Epic 2 stories and its retrospective marked `done` [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:79] — deferred, pre-existing
- [x] [Review][Defer] [Low] Add the intentionally preserved `awaiting-operator` value to the sprint-status schema comments [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:19] — deferred, pre-existing
- [x] [Review][Defer] [Medium] Separate unrelated Epic 1-7 tracking changes from the Story 8.1 baseline evidence so scope attribution is reviewable [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:51] — deferred, pre-existing

## Dev Notes

### Top Guardrails

- **Specification only.** Do not implement `Hexalith.EventStore.PayloadProtection`, add an adapter, modify runtime code, provision a backend, change `Hexalith.EventStore.slnx`, add package versions, alter `tools/release-packages.json`, update DAPR/AppHost topology, or touch persisted data in this story.
- **One contract authority.** The required spec file carries the ADR decisions. Do not create a second competing wire/security authority or move stable contracts into Parties/a new shared module without an approved replacement ADR.
- **No fake production proof.** Existing hooks, interface-only code, mocks, the custom-provider guide example, LocalDev, and in-memory implementations are prerequisites/test aids only.
- **No fabricated approval.** A complete draft without named approvals is not an approved gate. Open material decisions mean Story 8.2 remains `not authorized`.
- **Content-bound approval.** Approval follows the recorded SHA-256 and exact source identities, not merely the artifact path. Any approved-content change requires a new review and approval record.
- **No silent downgrade.** Missing, deleted, denied, unavailable, malformed, tampered, unknown, or opaque states remain distinct bounded outcomes. They never become plaintext or no-op by inference.
- **Preserve opt-in behavior.** `NoOpEventPayloadProtectionService` remains the default unless explicit engine registration and valid environment/options select the shared engine.
- **Preserve domain boundaries.** Parties policy, erasure semantics, reports/certificates, and UX stay in Parties. EventStore owns reusable infrastructure only.
- **Exact consumer provenance.** Because Parties is not a root-declared local submodule, the spec must cite the exact external Parties source SHA/artifacts it used. Do not initialize an undeclared or nested submodule to fill the gap.

### Mandatory Specification Structure

The exact output should be scannable and include at least:

1. Document control, decision status, baseline identities, spec/fixture SHA-256 values, and content-bound approval/authorization table.
2. FR37/NFR19/AD-23/AC traceability matrix.
3. Scope, non-goals, ownership, trust boundaries, and dependency/package diagram.
4. Existing Story 22.7 baseline and preservation constraints.
5. Canonical `pdenc-v2` envelope grammar and bounded parser rules.
6. Canonical AAD schema and property-path grammar with exact byte encodings.
7. Algorithm/key/nonce/tag/wrap identifiers, limits, budgets, and platform checks.
8. Policy/discovery and erasure-state contracts with exact public API inventory.
9. Key hierarchy, storage/naming, lifecycle, cache, resilience, audit, and zeroing rules.
10. Selected production backend, custody/credentials/environment boundary, failure taxonomy, and conformance plan.
11. Compatibility/read-routing matrix and typed outcomes.
12. Rollout, mixed history, historical reads, downgrade, migration, and rollback after v2 writes.
13. Threat model, no-leak matrix, positive/negative vectors, and expected evidence.
14. Stories 8.2-8.11 source/test/package/release/Parties handoff and predecessor sequence.
15. Accepted/rejected alternatives, limitations, open decisions, named approvals, date, and explicit `authorized`/`not authorized` decision.

### Existing Implementation Baseline — Reuse And Preserve

| Existing seam | Current state | Spec requirement |
| --- | --- | --- |
| `IEventPayloadProtectionService` | Provider-neutral event/snapshot protect/unprotect methods; additive default interface methods preserve older providers; cancellation propagates and otherwise-unclassified failures become `ProviderUnavailable`. The protect call has no property path, key version, sequence, message ID, or global position. | Decide whether new context is supplied through additive default methods/contracts or derived inside the engine. Do not break existing providers. |
| `EventStorePayloadProtectionMetadata` + carrier | Metadata v1 declares non-secret reference-only intent. The bounded `eventstore.protection` carrier applies printable/length/name/substring heuristics and maps detected malformed/unknown/forbidden data to opaque; missing metadata maps to legacy. Those heuristics are defense in depth, not proof that innocuously named or encoded secret/provider content cannot pass. | Prefer nonce/tag/cipher inside the bounded `pdenc-v2` payload envelope. Freeze a constructive allowlist with exact field semantics and no opaque extensions; add encoded/obfuscated-secret negatives. Any metadata change needs an intentional version/read migration. Preserve fail-closed parsing. |
| `PayloadProtectionState`, typed outcomes, unreadable taxonomy | Stable unprotected/protected/opaque states and separate missing, invalidated/deleted, unavailable, denied, consistency, malformed, unknown-version, opaque, and bytes/metadata mismatch reasons. | Extend additively or version explicitly. Map provider failures without exception-text parsing. |
| Readability decisions/workflows | Canonical EventStore-owned decisions cover rehydrate, publish, replay, rebuild, snapshots, restore admission, quarantine, and operator action. | Engine outcomes flow through this layer; do not create a parallel failure model or bypass irreversible restore/workflow state. |
| `EventPersister` | Serializes, protects every event, then allocates global positions and stages actor state; metadata and transformed bytes stay coupled. | Preserve all-protection-before-write and atomic actor flush. AAD cannot depend on later sequence/message/global-position values unless the call order/API is deliberately changed and proven. Never persist plaintext fallback. |
| `SnapshotManager` + `SnapshotRecord` | Protects before staging; durable snapshot state is currently `object`; unreadable protected snapshots are retained and load falls back to replay. | Freeze a deterministic v2 snapshot wrapper/serialization. Preserve retained unreadable snapshots and no plaintext fallback; decide whether advisory snapshot failure remains acceptable. |
| No-op DI registration | `TryAddSingleton<IEventPayloadProtectionService, NoOpEventPayloadProtectionService>` lets an explicit earlier registration win. | Preserve explicit opt-in; add production-safe validation later without silently changing default behavior. |
| Publisher/read/rehydrate/projection paths | Unprotect before domain use or plaintext publication; opaque/unreadable data fails closed; public/admin failures are bounded and support-safe. | Preserve these generic boundaries and freeze post-unprotect metadata semantics so plaintext is never paired with misleading protection state. |
| Crypto-shredding workflow/audit contracts | Provider-neutral lifecycle, restored-backup admission, operator decisions, and a 16-character SHA-256-prefix `KeyAliasFingerprint` exist; they do not execute a provider. | Bridge the engine to these contracts without deleting immutable events/audit history or absorbing Parties legal policy. Treat that truncated fingerprint only as redacted audit/idempotency correlation—never as durable key identity, lookup, selection, authorization, or wrapping input. |

### Hard Decisions That May Not Be Deferred To Story 8.2

- Exact engine/adapter package graph and public API ownership.
- Exact provider resource type and real integration environment.
- Exact format and algorithm identifiers; AES key, nonce, tag, and wrap parameters.
- Complete bounded envelope bytes and parser behavior.
- Complete injective AAD bytes and property-path grammar.
- DEK versus KEK identity/version semantics and rewrap/re-encryption consequences.
- Separate durable key ID, provider version ID, and display/audit fingerprint semantics with collision/migration rules.
- Nonce uniqueness design, crash/restart semantics, and per-key invocation budget.
- Exact historical routing/typed failures for every required format and snapshot state.
- Exact policy/erasure/discovery contract inventory and operational names.
- Key hierarchy/lifecycle/cache/retry/breaker/zeroing/audit responsibilities.
- Exact disabled/no-op, development-provider, invalid-backend, and approved-adapter mode/environment matrix plus real-backend conformance proof.
- Rollout, mixed-history, downgrade, and rollback after v2 writes.
- Threat model, vector corpus, no-leak contract, and all named approvals.

### Current Cryptographic And Provider Guidance

These are design inputs verified from the linked official sources on 2026-07-16, not pre-approved architecture choices. Story 8.1 records its retrieval/version evidence, and each implementing child must reverify the sources it consumes:

- NIST SP 800-38D remains the current final GCM standard. It recommends 96-bit IVs, requires nonce uniqueness, fixes the tag length per key, and bounds RBG-based use across instances. NIST opened a second pre-draft revision call on 2026-06-01; Story 8.3 must recheck Rev.1 before core implementation. Use the current final as normative until a replacement is final.
- On .NET 10, `AesGcm` uses a 12-byte nonce. Cross-platform tag support converges on 16 bytes because Apple supports only 16 while Windows/Linux support 12-16. If the ADR adopts this portable choice, use the tag-size constructor and check `AesGcm.IsSupported`; the story must still approve key length and algorithm ID.
- RFC 5116 requires nonce uniqueness and authenticated decryption to yield plaintext or FAIL. AAD must be injective/uniquely parseable, which rules out delimiter concatenation.
- If RFC 6901 JSON Pointer is selected for property paths, freeze escaping, arrays, duplicates, Unicode, and non-resolving behavior exactly. If JCS, deterministic CBOR, or a binary schema is selected for canonical bytes, name the standard/profile and application schema explicitly.
- NIST SP 800-57 Part 1 Rev.5 distinguishes new-write cryptoperiod from historical decrypt retention. Rotation must make new writes select the new version while retaining exact old-version identity until approved re-encryption/destruction.
- NIST SP 800-88 Rev.2 makes crypto-erasure confidence depend on all key copies, caches, backups/escrow, and wrapping strength. Deleting one primary row is not sufficient proof.
- `CryptographicOperations.ZeroMemory` protects only the supplied mutable span from dead-store elimination. Managed GC/provider copies and immutable strings prevent a claim of absolute process-memory erasure; document owned-buffer zeroization precisely.
- For an Azure candidate, ordinary Key Vault and Managed HSM support different key/wrap choices. Soft-delete/purge protection delay irrecoverable key destruction, and versioned key identity must remain available for old wrapped DEKs. The ADR must name the resource type, key type/size, wrap algorithm, API/SDK policy, RBAC/network boundary, and deletion semantics.
- Retry only understood transient/idempotent operations with bounded attempts and elapsed time, backoff/jitter, `Retry-After`, and a breaker. Lifecycle mutations require operation identities and reconciliation because timeout may leave completion ambiguous.
- When the engine is enabled, development providers must be rejected by startup validation outside exact `Development`; an absent environment is Production. The disabled default no-op remains allowed in every environment and makes no protection/production-readiness claim.

### Minimum Golden And Negative Vector Matrix

The spec must define expected inputs, outputs, typed failure, retry/permanence, zeroing, and no-leak evidence for at least:

- A fixed positive vector with exact DEK, nonce, AAD fields/bytes, plaintext, ciphertext, 16-byte tag if selected, envelope, and wrapped-key metadata; reproduce through at least two independent implementations/toolchains, record exact versions/commands and output hashes, and compare with applicable NIST CAVP vectors.
- One-bit changes, truncation, extension, and substitution of nonce, tag, ciphertext, algorithm, version, key reference, tenant, domain, aggregate, event/snapshot type, path, key version, and format.
- AAD ambiguities: missing/null/empty, delimiter-bearing fields, case, composed/decomposed Unicode, escaped path segments, array indices, duplicate property names, and NUL.
- Envelope duplicate fields, non-canonical text encodings, invalid characters/padding, integer overflow, huge declared/actual lengths, unknown identifiers, and rejection before unbounded allocation/provider calls.
- Parallel nonce use, injected duplicate, process restart/crash, cloned instance, rotation, budget edge/exhaustion, and uncertain counter recovery.
- Latest/new write, old-version read, DEK/KEK rewrap semantics, cancellation/crash between wrap/persist and rotate/invalidate, deleted/missing/denied/recovered key, stale cache, and restored backup after erasure.
- Provider unauthenticated/denied/not-found/throttled/timeout/5xx/cancellation, `Retry-After`, breaker transitions, thundering herd, and ambiguous lifecycle mutation completion.
- Owned-buffer zeroing after success, auth failure, provider failure, cancellation, rotation, erasure, and disposal—worded as owned-buffer evidence, not total memory proof.
- Startup in absent/Production/Staging/Test/custom environments versus Development, unsupported cryptography, and real-adapter proof distinct from LocalDev.
- Legacy, v1, redacted, unprotected, snapshot, mixed history, unknown v2, downgrade, and rollback after an actual v2 write.

### Testing And Evidence Requirements

- Story 8.1 validation is document/security review: structure and traceability, threat-model review, independent vector reproduction, compatibility/rollback review, provider/operations review, package/release review, and named approval validation.
- Runtime/build tests do not substitute for this approval gate. Conversely, Story 8.1 should not edit runtime code merely to make vectors executable.
- Machine-readable vector companions are allowed only when their exact digests are incorporated into the approved spec. Record reproducible result hashes for both independent toolchains.
- Stories 8.2-8.10 must extend, not replace, the existing Contract, Server, Client, Testing, and Integration security suites within their assigned slices. Tests use xUnit v3, Shouldly, and NSubstitute; run projects individually and use `.slnx` only for restore/build.
- Real-backend and G5 evidence must inspect persisted state, provider state/identity, package outputs, and rollback results—not only HTTP status, mock calls, interface shape, or LocalDev.
- Future code must use centralized package versions, `ConfigureAwait(false)`, nullable/analyzer rules, one C# type per file, source-generated logging, and no secret/raw payload logging.
- Record exact commands, tool/library/provider versions, environment identity, result counts, persisted evidence paths, limitations, and reviewer disposition in the spec.

### Expected Story 8.1 File Changes

- **NEW:** `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md`.
- **UPDATE during execution record only:** this story file's Dev Agent Record and normal sprint tracking performed by the development workflow.
- **No source/package/topology/consumer files are expected to change.** If a frozen decision contradicts AD-23 or requires a scope/ownership change, stop and run formal change control instead of editing architecture or code ad hoc.

### Stories 8.2-8.11 Planning Targets — Do Not Create Here

The approved decomposition assigns contracts/goldens to 8.2, the core engine to 8.3, compatibility readers to 8.4, policy/key lifecycle to 8.5, Azure conformance to 8.6, Server persistence/snapshots to 8.7, packages/release to 8.8, Parties parity to 8.9, post-v2 rollback to 8.10, and G5 closure to 8.11. Each child may update only the artifacts required by its frozen boundary.

Story 8.3 creates the approved non-packable core project and Story 8.6 creates the approved non-packable Azure adapter. Story 8.8 alone enables packing and must update `tools/release-packages.json`, all inventory statements/tests, package metadata, package-only consumer validation, SBOM/provenance, and release evidence atomically from 14 to 16. `AGENTS.md`, `CLAUDE.md`, and `.github/copilot-instructions.md` are not package authorities and remain unchanged. The inventory remains exactly 14 through Story 8.7.

### Project Structure Notes

- The single required spec belongs under `_bmad-output/implementation-artifacts`, not `docs/`, `src/`, or a submodule.
- `docs/` is product documentation, not scratch space. Story 8.1 does not revise the already-correct delivery-boundary guide unless a separately approved documentation correction is discovered.
- No UX file is changed: the July 16 decision has no EventStore UX surface; Parties UX remains consumer evidence.
- Do not initialize or modify an undeclared Parties checkout. Record an exact separately supplied source identity for review.
- Release inventory is manifest-driven and remains the 14 packages listed in `tools/release-packages.json` while the Story 8.3 and 8.6 projects remain non-packable; Story 8.8 owns the atomic 14-to-16 transition.

### References

- [Source: _bmad-output/initiative-eventstore/archive-v6/epics.md#Payload-Protection-Security-Gate] and [Source: _bmad-output/initiative-eventstore/archive-v6/epics.md#Story-8.1-Shared-Payload-Protection-Security-Spec-And-ADR] — sequencing, story, ACs, ownership, and exact output.
- [Source: _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md#6.9-Optional-Shared-Payload-Protection] and [Source: _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md#7-Cross-Cutting-Non-Functional-Requirements] — FR37 and NFR19.
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-23---EventStore-Owns-The-Optional-Shared-Payload-Protection-Engine-ADOPTED] — binding architecture ownership and implementation block.
- [Source: _bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-16.md#2.1-Explicit-ownership-decision] and `#7-Approval-State` — responsibility split and the limits of planning approval.
- [Source: docs/guides/payload-protection-and-crypto-shredding.md#Payload-and-Snapshot-Protection-Hooks] — current hook, metadata, state, failure, workflow, redaction, and deferred-engine boundaries.
- [Source: src/Hexalith.EventStore.Contracts/Security/IEventPayloadProtectionService.cs] — current provider-neutral API and backward-compatible defaults.
- [Source: src/Hexalith.EventStore.Contracts/Security/EventStorePayloadProtectionMetadata.cs] and [Source: src/Hexalith.EventStore.Contracts/Security/EventStorePayloadProtectionMetadataCarrier.cs] — current safe metadata v1 and fail-closed carrier.
- [Source: src/Hexalith.EventStore.Contracts/Security/UnreadableProtectedDataReason.cs] — typed failure taxonomy.
- [Source: src/Hexalith.EventStore.Contracts/Security/ProtectedDataReadabilityDecision.cs], [Source: src/Hexalith.EventStore.Contracts/Security/ProtectedDataReadabilityDecisionFactory.cs], and [Source: src/Hexalith.EventStore.Contracts/Security/ProtectedDataReadabilityDecisionStageCodes.cs] — canonical read/use decision contract.
- [Source: src/Hexalith.EventStore.Contracts/Security/CryptoShreddingWorkflowIdentity.cs], [Source: src/Hexalith.EventStore.Contracts/Security/CryptoShreddingWorkflowTransitions.cs], and [Source: src/Hexalith.EventStore.Contracts/Security/RestoredBackupAdmissionTransitions.cs] — current fingerprint, irreversible workflow, and restore-admission rules.
- [Source: src/Hexalith.EventStore.Server/Diagnostics/ProtectedDataDiagnosticRedactor.cs] and [Source: src/Hexalith.EventStore.Testing/Security/ProtectedDataLeakSentinel.cs] — current safe diagnostic and no-leak verification boundaries.
- [Source: src/Hexalith.EventStore.Server/Events/EventPersister.cs], [Source: src/Hexalith.EventStore.Server/Events/EventPublisher.cs], [Source: src/Hexalith.EventStore.Server/Events/SnapshotManager.cs], and [Source: src/Hexalith.EventStore.Server/Actors/AggregateActor.cs] — current persistence/readability boundaries to preserve.
- [Source: src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs] — no-op default and opt-in override behavior.
- [Source: tools/release-packages.json] — current 14-package release inventory.
- [NIST SP 800-38D, GCM](https://csrc.nist.gov/pubs/sp/800/38/d/final) and [2026 Rev.1 pre-draft call](https://csrc.nist.gov/pubs/sp/800/38/d/r1/2prd).
- [RFC 5116, authenticated-encryption interface](https://www.rfc-editor.org/rfc/rfc5116.html), [RFC 6901, JSON Pointer](https://www.rfc-editor.org/rfc/rfc6901.html), and [RFC 4648, canonical base encodings](https://www.rfc-editor.org/rfc/rfc4648.html).
- [NIST SP 800-57 Part 1 Rev.5, key management](https://csrc.nist.gov/pubs/sp/800/57/pt1/r5/final), [NIST SP 800-38F, key wrapping](https://csrc.nist.gov/pubs/sp/800/38/f/final), and [NIST SP 800-88 Rev.2, media sanitization/crypto erase](https://csrc.nist.gov/pubs/sp/800/88/r2/final).
- [.NET cross-platform cryptography](https://learn.microsoft.com/dotnet/standard/security/cross-platform-cryptography), [`AesGcm`](https://learn.microsoft.com/dotnet/api/system.security.cryptography.aesgcm.-ctor?view=net-10.0), and [`CryptographicOperations.ZeroMemory`](https://learn.microsoft.com/dotnet/api/system.security.cryptography.cryptographicoperations.zeromemory?view=net-10.0).
- [Azure Key Vault key types/algorithms](https://learn.microsoft.com/azure/key-vault/keys/about-keys-details), [rotation](https://learn.microsoft.com/azure/key-vault/keys/how-to-configure-key-rotation), [soft delete](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview), and [RBAC guidance](https://learn.microsoft.com/azure/key-vault/general/rbac-guide) — authoritative provider constraints supporting the specification's selected ordinary Azure Key Vault Premium profile.
- [ASP.NET Core environments](https://learn.microsoft.com/aspnet/core/fundamentals/environments?view=aspnetcore-10.0) and [.NET options validation](https://learn.microsoft.com/dotnet/core/extensions/options) — fail-start development-provider restrictions.

## Dev Agent Record

### Agent Model Used

OpenAI Codex (GPT-5)

### Implementation Plan / Decisions

- Build the single required spec incrementally in story task order, using normative content markers so approvals can bind a stable SHA-256 without a self-referential digest.
- Preserve every existing Story 22.7 contract and fail-closed read boundary; specify only additive future APIs and no runtime changes in Story 8.1.
- Treat the exact EventStore and Parties source identities plus primary cryptography/provider sources as the baseline before freezing wire, lifecycle, backend, and migration decisions.
- Validate each task with focused structural/security gates, then run the complete document/scope/fixture validation before requesting approval.
- Reopened decision: freeze the previously missing additive v2 snapshot carrier, occurrence-aware write/unprotect wrappers, completion context/outcome/hooks, and fail-closed legacy defaults before any Story 8.2 source edit.

### Independent Review And Approval Evidence

- Superseded approval packet: `AR-20260801-01` in section 18.1 of the authoritative spec; valid only for normative digest `0f841d5a72a0d0b10fa42a7e765b7282a810f3a5a2aa2b41da2001d17a054ae7`.
- Reviewer/approver: Jérôme Piquot, acting in all seven mandatory roles.
- Recorded: `2026-08-01T16:08:07Z` for normative digest `0f841d5a72a0d0b10fa42a7e765b7282a810f3a5a2aa2b41da2001d17a054ae7`.
- Independent reproduction: Node.js `v26.4.0`/OpenSSL `3.5.7` and Python `3.14.4`/cryptography `46.0.5`; both output SHA-256 `91744a9a620158fa982c0128e88c20eecd81764338e3e71a38eff526fbd53382`.
- Historical disposition: sections 12-17 reviewed, no open material findings, and documented residual risks accepted for the superseded digest.
- Replacement approval: `AR-20260913-01` in section 18.2, confirmed by Jérôme Piquot at `2026-09-13T12:31:46Z` in all seven mandatory roles for digest `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`; additive API and residual risks accepted with no open material finding; Story 8.2 authorized.

### Sprint tracker attribution

The tracker at the recorded baseline `76f122332216cc5d9b44a421bdbed3ab20d35f5e`
matches the tracker at `b200305978577530ee2e6ba9e92b886d26dc6f6f`, the parent of the
Story 8.1 activation commit. Review the tracker diffs for these commits to isolate the
story's changes from the intervening shared edits.

| Commit | Story 8.1 tracker change |
| --- | --- |
| `a48580b1c8e43e2dd434771400c0d8008587d040` | Moved Epic 8 and Story 8.1 from backlog to in progress. |
| `4bcf2484a09eb26490cb2d32ceb6df8949f90cc6` | Moved Story 8.1 from in progress to done and recorded that Story 8.2 was authorized for preflight. |

The Epic 1–7 changes in the baseline-to-approval tracker diff were already present
at `8f004ecf8be271ec5e76f97f944c1fc1154391c7`, the parent of the approval commit.
That parent also recorded the August planning split into Stories 8.2–8.11 and
kept Story 8.1 in progress.

### Debug Log References

- 2026-07-16: RED gate confirmed the required spec artifact was absent before implementation.
- 2026-07-16: Inspected EventStore HEAD `b200305978577530ee2e6ba9e92b886d26dc6f6f`, Story 22.7 contracts and every persist/read/publish/projection/admin/snapshot/restore/no-leak path.
- 2026-07-16: Resolved official Parties `main` SHA `4378dede55d92e489caf7aad63d6c2892e6f856d` and commit-pinned blob identities without initializing an undeclared checkout.
- 2026-07-16: Verified NIST, RFC, .NET 10, ASP.NET Core 10, and Azure Key Vault facts from primary sources; registered retrieval/revision/supersession posture for the implementing child that consumes each source.
- 2026-07-16: Task 1 focused document gate passed (281 lines, 19 unique external URLs, FR37/NFR19/AD-23/AC1-AC7 coverage, 14-package baseline).
- 2026-07-16: Task 2 RED gate confirmed ownership/package placeholders; focused green gate then verified the responsibility matrix, two-package graph, explicit opt-in/no-op behavior, fail-start environment matrix, and unchanged 14-package manifest.
- 2026-07-16: Task 3 RED gate confirmed wire-contract placeholders; Node.js 26.4.0/OpenSSL 3.5.7 and Python 3.14.4/cryptography 46.0.5 independently reproduced identical G-001 ciphertext/tag/envelope hashes and the NIST CAVP AES-256-GCM Count 0 tag.
- 2026-07-16: Task 3 focused gate verified the binary header/lengths, AAD/path schema, metadata allowlist, embedded wrapper/envelope hashes, and both independent crypto outputs.
- 2026-07-16: Task 4 RED gate confirmed compatibility/rollback placeholders; focused green gate verified the 15-route event matrix, snapshot routing, dual-read/single-write fence, irreversible v2 watermark, seven-step post-v2 rollback, and restore quarantine rules.
- 2026-07-16: Task 5 RED gate confirmed policy/lifecycle placeholders; focused green gate verified exact contract signatures, deterministic selection, ordered durable key reservation, lifecycle/cache deletion safety, bounded resilience, telemetry/audit names, and owned-buffer zeroing limits.
- 2026-07-16: Task 6 RED gate confirmed the backend placeholder; focused green gate selected an ordinary Premium Azure Key Vault with RSA-HSM-3072/RSA-OAEP-256, exact managed-identity/RBAC/private-network boundaries, constructive failures, truthful retention semantics, and a real-service G5 environment.
- 2026-07-16: Task 7 RED gate confirmed threat/no-leak placeholders; focused green gate verified 18 threat/misuse classes, constructive allowlists for every AC6 surface, the authenticated plaintext-or-failure invariant, G-001 key-record companion, and 138 named vector cases/families.
- 2026-07-16: Task 8 RED gate confirmed the handoff placeholder; focused green gate verified the source/test/package/topology/docs/consumer map, section-cited implementation sequence, atomic 14-to-16 package gate, and exact G5 evidence/Parties rollback packet.
- 2026-07-16: Task 9 disposition gate froze accepted/rejected decisions, limitations, migration posture, blocking approval/evidence register, authorization algorithm, and normative digest `efb419b5fa05d0b1d9bbf463261172cce181d5ada2c0c8d305751cc57497f440`; named independent reviews/approvals are absent, so the workflow halted with Story 8.2 not authorized.
- 2026-08-01: Rebound normative ownership to Stories 8.2-8.11 and recomputed the exact LF normative byte range as `0e45b08890039bdc16a53718cdc664bede18254656b44751863813b3bc1f50e8`; the recorded field matches. No approval existed to carry forward, all approval rows remain pending, Story 8.2 remains `NOT AUTHORIZED`, and Stories 8.3-8.11 remain blocked.
- 2026-08-01: BMad code review completed four adversarial layers, triaged 12 decisions/16 direct patches/3 defers/5 dismissals, and resolved every decision with the Administrator; all 28 accepted patches were applied without runtime, package, topology, or sprint-state changes.
- 2026-08-01: Executed the exact embedded Node.js and Python G-001 reproducers; both rebuilt manifest/AAD/envelope/wrapper from atomic fields and emitted identical output SHA-256 `91744a9a620158fa982c0128e88c20eecd81764338e3e71a38eff526fbd53382`.
- 2026-08-01: Verified 138 ordered unique V001-V138 registry entries, unique full-line normative markers, LF/no-BOM input, and exact normative digest `0f841d5a72a0d0b10fa42a7e765b7282a810f3a5a2aa2b41da2001d17a054ae7`; no approval or Story 8.2 authorization is implied.
- 2026-08-01: Jérôme Piquot independently reproduced both exact vector commands with Node.js `v26.4.0`/OpenSSL `3.5.7` and Python `3.14.4`/cryptography `46.0.5`; both output hashes matched `91744a9a620158fa982c0128e88c20eecd81764338e3e71a38eff526fbd53382`.
- 2026-08-01: Recorded approval packet `AR-20260801-01` at `2026-08-01T16:08:07Z`: sections 12-17 independently reviewed with no open material findings, all documented residual risks accepted, every mandatory role approved for the exact digest, and Story 8.2 authorized.
- 2026-09-13: Story 8.2 preflight at EventStore HEAD `dfc0ac557c43363159b55bffb4d40feceab1f787` recomputed the old digest, proved Contracts/Security byte-identical to approved source, and retained the 14-package manifest hash; it also confirmed that exact v2 carrier/context/completion signatures were absent.
- 2026-09-13: Reopened Story 8.1, froze the missing additive API and mandatory fail-closed default behavior, rebound current planning/source identities, superseded `AR-20260801-01`, and recomputed the LF/no-BOM normative bytes as `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`. No source edit is authorized pending `AR-20260913-01`.
- 2026-09-13: Jérôme Piquot confirmed `AR-20260913-01` at `2026-09-13T12:31:46Z` for the exact replacement digest/source in all seven mandatory roles, accepted the additive API and documented residual risks, and reported no open material finding. Story 8.2 source work is authorized.

### Completion Notes List

- Task 1 complete: created the single authoritative spec, content-bound digest model, traceability matrix, Story 22.7 path inventory, exact Parties provenance, and authoritative source register.
- Task 2 complete: froze ownership/trust boundaries, `Hexalith.EventStore.PayloadProtection` plus `Hexalith.EventStore.PayloadProtection.AzureKeyVault`, dependency/DI/options boundaries, atomic future 14-to-16 inventory change, and exact mode/environment behavior.
- Task 3 complete: froze the binary `pdenc-v2` envelope/carriers, strict bounded parser, AES-256-GCM and fresh-DEK ordinal nonce design, injective AAD/RFC 6901 profile, DEK-versus-KEK semantics, constructive metadata, and reproducible golden/CAVP evidence.
- Task 4 complete: froze per-record legacy/v1/redacted/v2/snapshot routing and typed failures, dual-read/single-write rollout, immutable-history migration posture, fail-closed downgrade constraints, real post-v2-write rollback, and irreversible restore admission.
- Task 5 complete: froze exact policy/erasure public contracts and precedence, deterministic event/snapshot selection, key identities/state keys/reservation protocol, lifecycle/rotation/deletion/restore ownership, cache/lease invalidation, resilience/reconciliation, telemetry/audit names, and honest zeroing guarantees.
- Task 6 complete: selected and constrained the ordinary Premium Azure Key Vault production adapter, RSA-HSM-3072/RSA-OAEP-256 profile, deterministic managed identity and least-privilege RBAC, private network, startup probe, failure mapping, backup-aware erasure limits, and real-service conformance evidence.
- Task 7 complete: froze assets/actors/attacker capabilities and 18 owned threat classes, authenticated plaintext-or-bounded-failure behavior, constructive no-leak allowlists across all required surfaces, an extended sentinel corpus, and 138 positive/negative/mutation/lifecycle/provider/rollback vectors.
- Task 8 complete: mapped every frozen decision to Stories 8.2-8.11, required exact section citations and predecessor gates, assigned the atomic two-package release/provenance/package-only proof to Story 8.8, and assigned the complete real-provider/Parties/rollback/G5 evidence chain through Story 8.11.
- Task 9 complete: Jérôme Piquot supplied content-bound approval in every mandatory role for the exact normative digest and accepted all documented residual risks.
- Task 10 complete: independent vector, compatibility, rollback, structure, traceability, threat, scope, and approval-evidence validation passed; Story 8.2 is authorized subject to its exact-digest/source preflight.
- Code-review patches complete: strengthened occurrence/path completeness, snapshot identity, policy traversal, bounded resources, state schemas/lifecycle/rotation, fleet fencing, ownership/zeroing and RNG truthfulness; expanded exact vectors and regenerated G-001/digest while preserving the hard authorization gate.
- Amendment complete: exact Story 8.2 public signatures and compatibility defaults are frozen and approved under replacement digest `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`; Story 8.2 implementation is authorized.

### File List

- `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md` (new)
- `_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-shared-payload-protection-security-spec-and-adr-plan.md` (updated)
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml` (updated)
- `_bmad-output/implementation-artifacts/evidence/story-8-2/preflight-before-adr-amendment.md` (new preflight evidence)

### Change Log

- 2026-10-05: Reconciled the present summary to the existing done state and current AR-20260913-01/AR-20260914-01 authority; retained all historical evidence and linked the detached unapproved Dapr amendment.

- 2026-07-16: Established authoritative Story 8.1 baseline and traceability; status remains in progress and Story 8.2 remains not authorized.
- 2026-07-16: Froze payload-protection ownership, package graph, explicit opt-in/no-op default, and production-safe startup matrix.
- 2026-07-16: Froze the canonical `pdenc-v2` wire/AAD/path/algorithm/nonce/metadata contract and independently reproduced its embedded golden.
- 2026-07-16: Froze historical compatibility, migration/rollout, downgrade, restore, and exercised post-v2-write rollback semantics.
- 2026-07-16: Froze policy discovery and the shared key hierarchy, durable lifecycle, deletion-safe cache, resilience, telemetry/audit, and owned-buffer zeroing contract.
- 2026-07-16: Selected the production Azure Key Vault resource/profile and froze custody, credential, RBAC, network, SDK/API, failure, retention, and real-service conformance restrictions.
- 2026-07-16: Completed the threat/misuse register, no-leak contract, fixed key-record companion, and exhaustive named verification-vector handoff.
- 2026-07-16: Froze the Story 8.2 implementation, package/release, real-backend, consumer, rollback, and G5 evidence handoff without changing runtime or release inventory.
- 2026-07-16: Froze ADR digest/disposition and recorded a hard approval-gate halt; no named approval, independent-review claim, or Story 8.2 authorization was fabricated.
- 2026-08-01: Rebound the former Story 8.2 umbrella handoff to Stories 8.2-8.11, assigned package/manifest authority solely to Story 8.8, recomputed the normative digest, and preserved `NOT AUTHORIZED` status pending all named approvals.
- 2026-08-01: Applied all 28 accepted adversarial-review patches, retained 3 pre-existing deferrals, regenerated the atomic two-toolchain golden and exact V001-V138 registry, and rebound the still-unapproved normative artifact to digest `0f841d5a72a0d0b10fa42a7e765b7282a810f3a5a2aa2b41da2001d17a054ae7`.
- 2026-08-01: Recorded Jérôme Piquot's independent reproduction/review and seven-role approval as `AR-20260801-01`; marked Story 8.1 done and authorized Story 8.2 for the exact digest/source preflight.
- 2026-09-13: Reopened Story 8.1, froze the missing exact Story 8.2 contracts/defaults, superseded the old approval, and blocked source work pending content-bound approval of digest `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`.
- 2026-09-13: Recorded `AR-20260913-01` content-bound approval, marked Story 8.1 done, and authorized Story 8.2 against the unchanged replacement normative digest.


## Migrated epic acceptance criteria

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

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR37 in the approved v6 planning sources.
- R2 — NFR1 in the approved v6 planning sources.
- R5 — NFR4 in the approved v6 planning sources.
- R6 — NFR7 in the approved v6 planning sources.
- R7 — NFR9 in the approved v6 planning sources.
- R9 — NFR12 in the approved v6 planning sources.
- R10 — NFR16 in the approved v6 planning sources.
- R11 — NFR17 in the approved v6 planning sources.
- R12 — NFR19 in the approved v6 planning sources.
