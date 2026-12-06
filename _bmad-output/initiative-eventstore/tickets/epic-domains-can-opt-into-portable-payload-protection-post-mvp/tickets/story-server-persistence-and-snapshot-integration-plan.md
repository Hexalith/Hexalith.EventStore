---
title: 'Story 8.7: Server Persistence And Snapshot Integration'
type: feature
created: '2026-11-06'
status: in-progress
route: dispatch
execution_disposition: dapr-kubernetes-successor-selected-8-12-runtime-capacity-gated
planning_change_approval_date: '2026-11-08'
planning_change_approval_source: 'Interactive project owner: continue and approve'
planning_change_proposal_sha256: 4b618adbca7c6802e41b6da40dac6b8d085ab81875921d6bb1293d9ec3dccd68
successor_planning_intent_id: S87-DAPR-K8S-20261108
successor_planning_intent_sha256: 16e9e8b72f48725d41737da860e7a92a3e8ac236549e4cd7cd132bfe87a88c81
successor_normative_status: qualified-owned-kind-revision-5-runtime-1.19.3-sdk-1.19.1-platform-gated
successor_runtime_approval_date: '2026-12-06'
successor_runtime_approval_source: 'Interactive project owner: ratify 1.19.3'
successor_runtime_version: 1.19.3
successor_sdk_approval_date: '2026-11-12'
successor_sdk_approval_source: 'Interactive project owner: approve 1.19.1'
successor_sdk_version: 1.19.1
successor_normative_sha256: 0c1bc65cbeea308997922c1bc8374a34c103bd952d1dd53c7940279da4d71f2a
successor_effective_authority_sha256: 4263552511dfa994131b17cfe14d070bfd57a90b5e52123e426b49fa0e7b80f5
predecessor_frozen_intent_disposition: historical-openbao-phase-retained
approval_date: '2026-11-07'
approval_source: 'Interactive project owner: approve and stop'
approved_intent_sha256: da45c41e7994a306295cb5bf1f3d0d6d55fb0861c5d72156173a5940ae316f55
review_loop_iteration: 0
baseline_commit: fd77eb18b548ca9c1f13b97014441a26d6179ee7
baseline_revision: e8ca5208013304df72fa1ec56b46830cc3138bc4
planning_revision: 6ef8dcd4fc75e9bf20e403f2baf326e882a05d69
story_key: 8-7-server-persistence-and-snapshot-integration
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-8-context.md'
- '{project-root}/_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-7-on-premises-backend-amendment.md'
- '{project-root}/_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-08.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-12-dapr-kubernetes-cryptography-amendment.md'
- '{project-root}/_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-dapr-kubernetes-cryptography-and-wrapped-key-conformance-plan.md'
- '{project-root}/_bmad-output/implementation-artifacts/spec-payload-protection-capacity-fixes.md'
- '{project-root}/_bmad-output/implementation-artifacts/spec-dapr-crypto-error-outcomes.md'
ticket: 7
v6_key: 8-7-server-persistence-and-snapshot-integration
---

**Authority precedence (approved planning change, 2026-11-08).** The owner said “continue and approve” for P1–P7 in the [Dapr/Kubernetes course correction](../../../sprint-change-proposal-2026-11-08.md). The frozen block below, its original digest/approval fields and OpenBao supplement are preserved as historical authority for the already-implemented first phase. The selected on-premises successor intent is `S87-DAPR-K8S-20261108` below; it replaces the OpenBao qualification approach only for subsequent planning. No new crypto schema/authority bytes or enabled Server wiring are authorized until Story 8.12's exact supplement/spec and real Kubernetes/gRPC qualification, latest-runtime, capacity and state/fleet/restore prerequisites pass. Do not resume the superseded OpenBao backend qualification merely because its frozen predecessor text is retained.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Server has typed hooks and an interaction-specific engine, but lacks shared-engine registration, compatibility routing and lifecycle integration. Its Azure prerequisite conflicts with the owner's selected on-premises path; no replacement backend is qualified yet.

**Approach:** Qualify a Platform-owned OpenBao software-key backend, then connect shared-engine integration through existing actor hooks. Start with neutral Contracts/Dapr backend work; qualify the component and complete capacity work before Server host wiring.

**Owner decisions (2026-11-07):** Option 2 selects the on-premises Platform path; subsequent option 1 accepts software-managed OpenBao keys in place of hardware protection for qualification. Final plan approval, deployment and post-MVP scheduling are distinct.

## Boundaries & Constraints

**Always:** Preserve trusted occurrence identity, actor-owned atomic append, durable reservation before payload staging, completion only after proven persistence, monotonic fences, current tenant authorization, typed unreadability and buffer clearing. Retain interaction-specific authority/recovery semantics and exactly one default no-op service.

**Never:** Infer custody from hosting, treat fake crypto as production proof, rewrite frozen approvals or mark Azure 8.6 complete. Platform owns Kubernetes infrastructure at `192.168.1.30`. Use Dapr for the application boundary; provider internals stay in Platform. Both future projects remain non-packable; the manifest remains 14. No deployment or infrastructure mutation is included.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected behavior | Failure handling |
|---|---|---|---|
| Default startup | Registration omitted or Disabled | Existing no-op; no backend access | Safe bounded diagnostics |
| Enabled startup | Explicit closed options and current authority | Validate mode, backend, state profile and leases | Refuse startup on ambiguity |
| Event batch | Typed events and trusted sequence/type context | Protect/reserve all before staging; actor commits | No partial staging or plaintext fallback |
| Crash/cancellation | Reserved keys or uncertain commit | Recover using exact durable source evidence | Retain uncertainty; never infer absence |
| Snapshot | Registered type and generated metadata | Authenticate before deserialize; journal completion | Preserve unreadable bytes; safe replay baseline |
| Mixed reads | Plain, legacy, v2, opaque history | Shared typed routing; stop at first unreadable | No disclosure/checkpoint advancement |

</frozen-after-approval>

## Approved successor intent — S87-DAPR-K8S-20261108

Consume the qualified Dapr Kubernetes cryptography backend and versioned key records from Story 8.12, then connect shared-engine integration through existing actor hooks. Preserve actor-owned atomic staging, trusted occurrence identity, durable reservation/completion, every typed read route and the capacity/state/fleet gates.

The SHA-256 above covers only the exact UTF-8 intent paragraph, without its trailing newline. It identifies the planning text accepted in proposal P5; it is not an effective lifecycle authority digest. Current targets are stock Dapr runtime/CLI 1.19.1, SDK 1.19.1 (owner approval and supplement revision 4, 2026-11-12), `crypto.dapr.kubernetes.secrets/v1` and supported gRPC Encrypt/Decrypt for DEKs. Event/snapshot pdenc-v2 and AAD remain unchanged; new versioned wrapped-key storage, software-KEK custody, Alpha support posture and the proposed successor size bound require 8.12 approval/conformance. V1 records retain their exact schema and 512-byte bound.

Existing binding DTOs, backend/tests and interaction-specific authority/recovery behavior remain retained. Platform's new owning-repository handoff is dedicated immutable/versioned Kubernetes key Secrets, provisioning/rotation RBAC, custody/backup/restore and rehearsal; the custom RSA/OpenBao payload binding is no longer this path's prerequisite. Ordinary OpenBao operational/application secrets remain in scope of their existing stories. Azure 8.6 remains incomplete/deferred.

## Code Map

Paths below are relative to `src/` unless prefixed with `tests/`.

- `Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj`: existing shared-core source linking; avoid duplicate engine dependencies.
- `Hexalith.EventStore.Server/Events/EventPersister.cs`, `SnapshotManager.cs`: existing preparation and typed interaction hooks; preserve atomic staging and advisory snapshot semantics.
- `Hexalith.EventStore.Server/Actors/AggregateActor.PayloadProtection.cs`: existing completion journal, reminders and exact-source recovery; reuse with `AggregateActor.cs`.
- `Hexalith.EventStore.Server/Events/DaprLogicalEventReader.cs`: read seam; preserve publication, projections, Streams and Admin authorization.
- `Hexalith.EventStore.PayloadProtection/`: reuse router, coordinators, resolver and capability probe. `PayloadProtectionBackend.cs`/`PayloadBackendResult.cs` own the SPI/512-byte cap; existing authority checks require explicit profile selection.
- `Hexalith.EventStore.Contracts/Security/PayloadKeyBackend*.cs`: neutral owned request/response/profile, closed operations/outcomes, generated JSON context and strict 16 KiB codec.
- `Hexalith.EventStore.PayloadProtection/DaprPayloadProtectionBackend.cs`, `PayloadKeyBackendTransportAuthority.cs`: one-attempt logical binding transport with mandatory installed authority/authentication and exact-original absence proof; no default production bridge or provider fallback.
- `Hexalith.EventStore.PayloadProtection/PayloadProtectionAuthorityProfile.cs`, `PayloadProtectionOptions.cs`, `PlatformCustodyPayloadProtectionOptions.cs`, `PayloadProtectionServiceCollectionExtensions.cs`, `PayloadProtectionStartupValidator.cs`, `PayloadProtectionRegistrationLog.cs`: closed presets/options, disabled no-op validation and pre-start Enabled refusal while qualification is pending.
- `tests/Hexalith.EventStore.Contracts.Tests/Security/PayloadKeyBackendContractTests.cs`, `tests/Hexalith.EventStore.PayloadProtection.Tests/DaprPayloadProtectionBackendTests.cs`, `tests/Hexalith.EventStore.Server.Tests/Configuration/PayloadProtectionRegistrationTests.cs`: first-phase wire, transport, authority, budget/ownership and actual Server no-op evidence.

## Tasks & Acceptance

**Execution after exact specification/supplement approval:**

- [x] `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-7-on-premises-backend-amendment.md` — bind final approval to normative/effective digests before changing effective policy.
- [x] `_bmad-output/initiative-eventstore/archive-v6/epics.md` — reconcile 8.7's dependency to qualified on-premises conformance after approval; preserve Azure 8.6 deferral and retain separate reconciliation of the later 8.8 release assumptions.
- [x] `_bmad-output/implementation-artifacts/deferred-work.md` — verify capacity/erasure-memory prerequisites; carry enrollment, shared namespace, restore identity and legacy-history obligations. Preserve entries. Platform qualifies its component in separately scoped work.
- [x] `src/Hexalith.EventStore.Contracts/Security/` — add the amendment's bounded neutral request/response/profile, closed operations/outcomes and JSON context.
- [x] `src/Hexalith.EventStore.PayloadProtection/DaprPayloadProtectionBackend.cs`, `PayloadProtectionAuthorityProfile.cs` — implement neutral transport and closed authority selection; preserve existing/Azure authority. Thread the preset through state, leases, reservation, deployment, reconciliation and restore-fence validation without migrating existing roots.
- [x] `src/Hexalith.EventStore.PayloadProtection/PayloadProtectionServiceCollectionExtensions.cs` — implement first-phase closed options/startup validation; preserve Server's default registration and interaction semantics. Enabled registration deliberately fails before hosted services while prerequisite admission is unavailable.
- [x] `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-08.md` — apply the approved Dapr/Kubernetes planning direction and record the separately identified successor intent while preserving original frozen bytes, baseline and first-phase evidence.
- [x] Story 8.12 — approve its exact successor spec/supplement and qualify the built-in Kubernetes/gRPC backend plus versioned wrapped-key records. Revision 5 (runtime 1.19.3 / components-contrib 1.19.3 / SDK 1.19.1, normative `0c1bc65c…`, effective `42635525…`) and fresh owned-kind results satisfy the bounded EventStore handoff; Platform target and host/state/fleet/restore prerequisites still precede Server admission/wiring.
- [ ] Story 3.21 / Builds — accept an exact qualified runtime, CLI and SDK tuple with the required runtime regressions, adoption, and reseal evidence. The bounded 8.12 qualification is on runtime/CLI/SDK 1.19.1. D5 admits runtime 1.19.2 to Story 3.21 candidate intake. Complete the state/fleet/restore prerequisites independently and retain the completed capacity/index/erasure-memory evidence.
- [x] `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/` — extend the isolated PF-02 evidence for the existing daprd 1.19.1/PostgreSQL v2 fixture. Run two simultaneous sidecars with distinct app IDs and the same fixed component-name key prefix. Verify immediate cross-app strong reads and ETags, then a successful ETag transaction and the persisted rollback of a stale transaction with a companion write. Exercise the existing capability probe on this profile. See [local verification](#isolated-two-app-pf-02-verification--2026-11-26).
- [ ] `src/Hexalith.EventStore.PayloadProtection/PayloadProtectionServiceCollectionExtensions.cs`, `src/Hexalith.EventStore.Server/Configuration/` — after qualified backend/capacity/state/fleet evidence exists, finish enabled host admission and exactly-one engine replacement for each approved write mode.
- [ ] `src/Hexalith.EventStore.Server/Events/`, `src/Hexalith.EventStore.Server/Actors/AggregateActor.PayloadProtection.cs` — connect generic occurrence, reservation/completion and typed reads through existing atomic boundaries; cover every owning Server/Admin read path before completion.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/`, `tests/Hexalith.EventStore.PayloadProtection.Tests/`, `tests/Hexalith.EventStore.Server.Tests/Configuration/PayloadProtectionRegistrationTests.cs` — verify first-phase wire/options/refusal, authority, compatibility/lifecycle unit behavior and the actual Server no-op; retain existing coverage and the two environment-dependent package-artifact skips.
- [ ] `tests/Hexalith.EventStore.Server.Tests/` — after host admission, complete the generic persistence, snapshot, recovery, every-read-path and approved writer-mode matrix.
- [ ] `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/`, `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/` — prove the approved real backend, then persisted events/snapshots, reservations, recovery and checkpoints through real Dapr.

**Acceptance Criteria:**

- Given missing backend/capacity evidence, when host activation is evaluated, then it remains blocked; neutral contract/backend work can proceed independently.
- Given authorized integration, when startup and fault matrices execute, then default behavior and all existing interaction guarantees survive.
- Given failed reads or writes, when durable state is inspected, then no partial staging, unsafe replay, plaintext fallback or false completion occurs.
- Given full 8.7 completion, when assessed against the reconciled criteria, then exact supplement, predecessor, source, real persisted backend and named approval evidence exists; Azure deferral is not Azure completion.

## Implementation Notes

- 2026-11-07: The interactive owner answered “approve and stop,” approving this spec and the amendment's exact recorded normative/effective digests. The frozen intent is locked; its SHA-256 covers the opening tag through the closing tag, excluding the following newline. No implementation started. A later resume may begin EventStore contract/backend work; Platform qualification, capacity work and Server host-wiring gates remain.
- 2026-11-07 resume: `$bmad-build 8.7` authorized continuing the approved first phase from HEAD `37f0b65efc0453d60f0cb6da5ca6ef2b2d370e0c`. The existing `baseline_commit` was preserved. Implemented neutral Contracts/Dapr backend and explicit authority profiles; all Enabled registrations refuse before any hosted service can start. Disabled validation inspects descriptors without invoking factories and retains exactly one real Server no-op. Existing interaction-specific authority/recovery code was not generalized into host wiring.
- Provider/runtime response copies, installed Platform authority admission, native carrier validation, real custody/backup/restore behavior and persisted Server integration still need the approved real-service lane. The unit transport authority is a classification fixture, not a production bridge. Both future projects remain non-packable; the release manifest remains 14.
- Source inspection confirmed that index setters still rewrite all pages and erasure observations remain an unbounded lifetime dictionary. The separately approved capacity work is incomplete. Existing shared-namespace, enrollment, host-incarnation, restore-identity and retained-history obligations were carried forward without closing their ledger entries.

## Spec Change Log

- 2026-11-08: Owner “continue and approve” accepts all P1–P7 at proposal SHA-256 `4b618adbca7c6802e41b6da40dac6b8d085ab81875921d6bb1293d9ec3dccd68`. Applied the planning-only Dapr/Kubernetes successor and `S87-DAPR-K8S-20261108` intent. OpenBao frozen block, supplement, old approval digests and original baseline remain unchanged; Story 8.12's exact normative authority and real qualification plus runtime/capacity/state/fleet gates precede further host wiring. No runtime implementation, key-record migration or status advancement follows from this record.

- 2026-11-07: Reconciled Story 8.7's on-premises dependency and recorded the separate Story 8.8 release reconciliation gate. Split implementation tasks into completed first-phase work and pending qualification/host integration. The frozen intent and normative supplement remain byte-identical to approval; no authority transition or predecessor-record rewrite was added.

## Review Triage Log

- First-phase implementation audit fixed: temporary decoded-array ownership on malformed wire input; clearing base64 scratch buffers; implicit predecessor authority in reservation/restore calls; distinguishing missing keys from exact-original mutation absence; bounding private absence-proof exceptions; Disabled validation invoking service factories; and Enabled startup racing hosted services. Added transport authentication, combined Profile/Wrap deadline, cancellation ownership, full Platform-profile reservation/completion and real Server no-op regressions.
- Full-story review/completion remains pending at implementation step 3 because the separately scoped qualification/capacity and Server tasks are incomplete. No `in-review`/`done` transition, release authority or G5 closure is claimed.

## Verification

Run the amendment's exact source-mode build/unit/golden commands; then qualified real-Dapr/backend and Server lanes at their dependency gates. Require persisted end-state assertions and zero selected live skips. Planning checks cover links, digests and whitespace. Runtime/CI/cluster checks remain pending.

### First-phase local evidence — 2026-11-07

All commands ran from the EventStore root. Debug builds use source references; built test assemblies run independently.

```bash
dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll
dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll
dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.Configuration.PayloadProtectionRegistrationTests
dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll
node scripts/payload-protection/verify-golden-vectors.mjs
python3 scripts/payload-protection/verify-golden-vectors.py
```

- All four final builds passed with zero warnings/errors.
- Contracts: 1,569 total, 1,567 passed, zero failed, two existing package-artifact skips. `PackagedReminderApiTests.PackagedReminderApiRunsWithoutWorksTypes` and `TrustedEffectPackageContractTests.NamedPackagesExposeTrustedEffectContracts` require `EVENTSTORE_PACKAGE_CONTRACT_DIR`, which was unset. New `PayloadKeyBackendContractTests`: 30/30, zero skips.
- PayloadProtection: 1,061/1,061 passed, zero skips, 26.713 s, after the final options changes. This includes transport/authority/options, existing compatibility/crypto/lifecycle and Platform-profile reservation/completion tests against the unit store.
- Server: rebuilt source-linked core; `PayloadProtectionRegistrationTests` 2/2 passed, zero skips. The full Server suite and real Server integration were not run in this first phase.
- Retained Azure companion: 192/192 unit tests passed, zero skips. This proves source/unit compatibility, not Azure conformance or Story 8.6 completion.
- Node and Python independently passed V001–V003 with unchanged base normative digest `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`, envelope SHA-256 `247381efe70c9c4844af998ddec864b41665461b466bda418beb8edc0e5406be` and wrapper SHA-256 `35388a17c7d950f775378c47b6263d75088be358fbe6372a71f2bec55a3356c3`. Their 135 future vectors were not executed.
- Aspire baseline: `aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive --format Json`, followed by `aspire describe`, reported all 30 resources Running before code edits. The task-owned AppHost was then stopped through Aspire before builds.
- Frozen intent SHA-256 remains `da45c41e7994a306295cb5bf1f3d0d6d55fb0861c5d72156173a5940ae316f55`; supplement normative SHA-256 remains `43fc3400f9e01662eac5ad945407711d0d24a744685e92cef203c2162106e2d3`; derived `SHA256(ASCII HXPA || 02 || predecessor || supplement)` remains `835f96ca5b4253f0598712a40773df468f02bd48f518eb0313794addfdc9b180`.

Local scratch logs are `/tmp/story87-{contract,core,server,azure}-build.log`, `/tmp/story87-contract-tests.log`, `/tmp/story87-core-tests.log`, `/tmp/story87-server-focused.log`, `/tmp/story87-azure-tests.log`, `/tmp/story87-contract-focused.log`, `/tmp/story87-node-goldens.log` and `/tmp/story87-python-goldens.log`. They are local verification output, not CI artifacts or immutable qualification evidence. Concurrent Story 2.17 changes were preserved.

### Frozen matrix audit

- Default startup: actual omitted/Disabled Server no-op cases ran and passed, including no Dapr client resolution.
- Enabled startup: first-phase closed options/refusal cases ran in the core suite. Successful qualified backend/state/fleet startup remains gated and untested.
- Event batch, crash/cancellation recovery, snapshot, and mixed Server reads: existing core unit coverage ran; the frozen matrix's full Server persisted-state assertions remain pending. A unit-store reservation/completion result does not satisfy those Server/live matrix rows.

No real OpenBao component/conformance, cluster/key operation, capacity completion, generic Server host activation, CI run or full-story matrix success is claimed.

### Resume verification and prerequisite audit — 2026-11-07

Rechecked the approved scope at EventStore HEAD `2bd75f6b26a41cc58fc69e991ebf87b106ce7eb1`. The original baseline, frozen intent, base normative bytes, supplement and derived authority are unchanged. The existing first phase remains implemented; no runtime implementation changed during this resume. All unchecked tasks remain gated and the story stays `in-progress`.

- Repeated all four source-mode Debug build commands above: zero warnings and errors. PayloadProtection passed 1,061/1,061 (26.228 s), retained Azure units passed 192/192 (2.920 s), and actual Server omitted/Disabled registration passed 2/2 (0.117 s), all with zero skips. These are unit results, not real-service qualification.
- The full Contracts command above returned exit 1: 1,569 total, 1,566 passed, one failed, two existing package-artifact skips (195.289 s). `CorrectiveOciProvenanceReleaseTests.RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs` encountered `NETSDK1047`: shared assets lacked `net10.0/linux-musl-x64` for Admin.Abstractions and `net10.0/linux-musl-arm64` for the EventStore host. Other project builds overlapped this first run. The isolated rerun below, after all other builds/tests stopped, passed 1/1 with zero skips (26.158 s); this supports build-output interference but does not replace the recorded full-run failure. The focused neutral wire contracts passed 30/30 with zero skips (0.148 s).
- Node and Python again passed V001–V003 with the unchanged envelope/wrapper hashes; their 135 future vectors remain unexecuted. All four approved digests were recomputed and matched the preceding evidence. The release manifest still contains 14 packages and both future projects remain non-packable.

```bash
dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -method Hexalith.EventStore.Contracts.Tests.Packaging.CorrectiveOciProvenanceReleaseTests.RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs
dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Security.PayloadKeyBackendContractTests
```

The prerequisite inspection command `rg -n 'PayloadKeyBackend|rsa-3072|payload-key-v1|PlatformCustody' references/Hexalith.Platform/infrastructure/Hexalith.Platform.Custody.Dapr references/Hexalith.Platform/infrastructure/Hexalith.Platform.Custody.Dapr.Tests` returned exit 1 with no matches. The checked-out component still lacks the neutral RSA backend required for the real OpenBao/Dapr lane. `PayloadKeyIndexes.SetScopeEntry` and `SetInventoryEntry` still rewrite every page; `ErasureStateRegistry._observations` remains a lifetime dictionary without eviction. The separately scoped Platform qualification and capacity work therefore remain necessary before Server admission or wiring can proceed. No Platform changes, live provider/cluster operations, stored-history scan or full Server/live matrix ran. This audit supplies no new authority and closes no prerequisite.

Fresh local logs are `/tmp/story87-resume-{contract,core,server,azure}-build.log`, `/tmp/story87-resume-{contract,core,azure}-tests.log`, `/tmp/story87-resume-server-focused.log`, `/tmp/story87-resume-contract-oci-isolated.log`, `/tmp/story87-resume-contract-focused.log` and `/tmp/story87-resume-{node,python}-goldens.log`. They are local scratch output, not CI artifacts or immutable qualification evidence.

### Focused resume verification and prerequisite audit — 2026-11-08

Loaded this specification and all three frontmatter context files at EventStore HEAD `e1980560934736688a05a53a0aadc9397277afae`. The checked-out Platform revision remains `019f593544ad157036b7d12173ff89a16464f3cc`. The approved first phase is already implemented; all remaining implementation tasks require the separately scoped prerequisites. No runtime source changed during this resume, and Story 8.7 remains `in-progress`.

The prerequisite command below returned exit 1 with no matches:

```bash
rg -n 'PayloadKeyBackend|rsa-3072|payload-key-v1|PlatformCustody' references/Hexalith.Platform/infrastructure/Hexalith.Platform.Custody.Dapr references/Hexalith.Platform/infrastructure/Hexalith.Platform.Custody.Dapr.Tests
```

The checked-out component therefore still lacks the approved neutral RSA backend. Source inspection also confirms that `PayloadKeyIndexes.SetScopeEntry` and `SetInventoryEntry` rewrite every addressed page, while `ErasureStateRegistry._observations` remains a lifetime dictionary without eviction. Their existing capacity entries and the retained host/state/fleet/restore/history obligations remain open. The amendment's separately scoped Platform conformance and capacity conditions still prevent Server admission and wiring; this resume supplies no replacement evidence or new authority.

Narrow verification exercised the existing first phase without repeating the unrelated full Contracts packaging suite:

```bash
dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Security.PayloadKeyBackendContractTests
dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll -class Hexalith.EventStore.PayloadProtection.Tests.DaprPayloadProtectionBackendTests
dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.Configuration.PayloadProtectionRegistrationTests
node scripts/payload-protection/verify-golden-vectors.mjs
python3 scripts/payload-protection/verify-golden-vectors.py
```

- All three source-mode Debug builds passed with zero warnings/errors.
- Neutral wire contracts passed 30/30 (0.150 s), Dapr backend/options/authority cases passed 40/40 (0.451 s), and actual Server omitted/Disabled registration passed 2/2 (0.116 s), all with zero failures/skips. These cover first-phase identity/bounds/ownership, explicit authority, Enabled refusal before service resolution and real Server no-op preservation. They do not cover successful qualified Server activation or the full persisted-state matrix.
- Node and Python independently passed V001–V003 with the unchanged envelope and wrapper hashes; their 135 future vectors remain unexecuted. Recomputed frozen intent, base normative, supplement and derived effective-authority digests match the approved values recorded above. The release manifest still has 14 packages and both future projects remain non-packable.
- No full unit suite, real OpenBao/Dapr conformance, persisted Server/live matrix, stored-history scan, CI, Platform edit, cluster/key operation or infrastructure mutation ran. Azure 8.6 remains incomplete/deferred. The original `baseline_commit`, all frozen/approved bytes, unchecked tasks and predecessor obligations are unchanged.

Local scratch logs are `/tmp/story87-20261108-{contract,core,server}-build.log`, `/tmp/story87-20261108-{contract,core,server}-focused.log` and `/tmp/story87-20261108-{node,python}-goldens.log`. These are local verification output, not CI artifacts or immutable qualification evidence.

### Successor prerequisite audit — 2026-11-12

Loaded this specification and all four frontmatter context files in full at EventStore HEAD `35131a50028c638321d910f1529d3504b105662c`. The checked-out Builds source is `3c2f5944aaa28dc7854a00a8a9df171aa810b0c7`; Platform is `add09b79e61b6e08469bc37f9ec12e82899531db`. The earlier OpenBao/capacity audits above describe their historical inputs. The selected successor has progressed since those audits:

- [Story 8.12](story-dapr-kubernetes-cryptography-and-wrapped-key-conformance-plan.md) is `done` for its bounded EventStore handoff. Its [approved revision 3 supplement](../../../archive-v6/implementation/spec-8-12-dapr-kubernetes-cryptography-amendment.md) binds normative SHA-256 `14eb081c36c1122b337c75ee1d341afc7db0a01ea107ed83596817ddcfd33881` and effective authority `29ec85464835a52d3e4548826b1a5495ceb85e70007e1cbefdea042f852d8c44`. It defines `WrappedDekV2`, the 2,048-byte envelope ceiling and `wrapped-dek-v2` reader capability. Its owned-kind conformance is retained evidence for that bounded subject; it does not attest the Platform target.
- [Gate 1 capacity fixes](../../../../implementation-artifacts/spec-payload-protection-capacity-fixes.md) are `done`: current source uses touched bucket pages and point membership reads, and erasure observations have a 65,536-scope eviction bound. The former all-page mutation and lifetime-dictionary blockers are resolved. The ledger still carries whole-inventory verification/retirement scaling and multi-key restore limits; the completed slice did not close those obligations.
- [Gate 2 Dapr error outcomes](../../../../implementation-artifacts/spec-dapr-crypto-error-outcomes.md) is `done`: the generated gRPC transport surfaces structural statuses on the calling task. The SDK-hidden-failure/unobserved-exception blocker is resolved for the crypto path. The singleton transport lifetime and controlled inventory rollout/retirement duties remain with Server integration.

**Admission remains blocked under this spec's acceptance criteria.** The following conditions are not satisfied by those completed slices or the local tests below:

1. **Current SDK subject differs from the approved profile.** Revision 3 section 2 names `Dapr.Protos` 1.19.0 from `Dapr.Client` 1.19.0. The checked-out Builds catalog selects 1.19.1, and the freshly restored Contracts/core assets resolve both `Dapr.Client/1.19.1` and `Dapr.Protos/1.19.1`. Successful unit results on that graph do not extend the content-bound 1.19.0 approval or qualify its replacement. Reconcile the exact SDK input and its required qualification under the owning authority before admission; do not change Builds pins or approved normative bytes as part of this audit.
2. **Platform qualification remains bounded.** Supplement section 8 explicitly leaves in-cluster sidecar injection/API authentication, component scopes, production workload identity/RBAC separation, encryption at rest, Secret/etcd backup and restore, target-cluster rotation and old-key retention blocked. Story 3.21 also remains `in-progress`; its refresh slice records passing runtime regressions alongside five failed broker guarantees and pending Platform/AD-26/4.16 handoffs. No accepted target deployment or current fleet authority is inferred.
3. **Host/state/fleet/restore/history obligations remain open.** Retain PF-02 component/profile selection and the shared key namespace, environment-wide enrollment and root-removal proof, fresh host incarnations after lease lapse, authority-generation transitions, exact backup/live fence/lifecycle/Reserved-operation identity, fair reconciliation, inventory rollout/retirement, and the identity-history/legacy JSON bounds/ordinary `$enc` history inventories recorded in `deferred-work.md`. No stored-history inventory or persisted generic Server matrix ran during this audit.

Accordingly, `AddEventStorePayloadProtection` still refuses every Enabled mode before service resolution, and the existing interaction-specific actor hooks remain unchanged. No runtime source, dependency, submodule, cluster/key resource or infrastructure was modified. The spec and sprint status remain `in-progress`; no unchecked full-story task, Azure 8.6, release or G5 gate is closed. This audit updates prerequisite evidence only and grants no new authority.

Verification used the current repository SDK 11.0.100 and `net11.0` outputs, reflecting the already-landed framework change. Builds were serialized; test assemblies ran independently:

```bash
dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Security.PayloadKeyBackendContractTests
dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net11.0/Hexalith.EventStore.PayloadProtection.Tests.dll
dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.Configuration.PayloadProtectionRegistrationTests
dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net11.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll
node scripts/payload-protection/verify-golden-vectors.mjs
python3 scripts/payload-protection/verify-golden-vectors.py
```

- All four builds passed with zero warnings/errors. Neutral Contracts passed 30/30; the full core unit suite passed 1,244/1,244; real Server omitted/Disabled registration passed 2/2; retained Azure units passed 192/192. All selected tests had zero failures/skips. These are source/unit compatibility results on the current graph, not current backend/host qualification.
- Node and Python independently passed V001–V003 with the unchanged normative, envelope and wrapper hashes. Their 135 future vectors remain unexecuted. Recomputed original 8.7 frozen intent, successor planning intent, base normative, historical OpenBao supplement/effective authority and revision 3 Dapr supplement/effective authority digests match their recorded approvals. The original baseline and frozen bytes are unchanged; the manifest remains 14 and both future projects remain non-packable.
- The full Contracts packaging suite, full Server suite, live Kubernetes/Dapr/Server lanes, hosted CI and target operations were not run. Local logs are `/tmp/story87-20261112-{contract,core,server,azure}-build.log`, `/tmp/story87-20261112-{contract,server}-focused.log`, `/tmp/story87-20261112-{core,azure}-tests.log` and `/tmp/story87-20261112-{node,python}-goldens.log`; these are local scratch output only.

### SDK 1.19.1 approval and successor verification — 2026-11-12

The interactive project owner answered **"approve 1.19.1"** after the prerequisite audit above. This resolves its SDK-input approval mismatch. The [Dapr Kubernetes supplement](../../../archive-v6/implementation/spec-8-12-dapr-kubernetes-cryptography-amendment.md) is now revision 4, with only its four current section 2 SDK references changed to `Dapr.Client`/`Dapr.Protos` 1.19.1. Normative SHA-256 is `3489775e15bdc5b7ffad4a67f37c6372a23d50b213095e26bd45e1514ad285bd`; derived effective authority is `5d11b464555ac1f40fde3eadfd03c2a3f984f0770d594b30062a4cc641e34204`. Earlier approvals and tests retain their historical subjects. The original 8.7 baseline/frozen intent, 8.12 frozen intent, base/lifecycle/OpenBao authorities, pdenc-v2/AAD and key-record schemas are unchanged.

Code constants, bound assertions and authority comments now name revision 4. A new `KeyRecordAuthorityTests.RevisionThreeFenceDeploymentAndCapabilityBytesAreRefusedWithoutRestamping` regression proves the previous SDK authority is refused for all three durable authority schemas, with input bytes unchanged. No existing root or history was migrated. Package pins and submodules were not changed; Builds already selected 1.19.1. `dotnet-inspect` reported no public API changes for either Dapr.Client or Dapr.Protos from 1.19.0 to 1.19.1; that comparison alone is not behavioral qualification.

Fresh source-mode Debug verification used .NET SDK 11.0.100. The core and live assets both resolve `Dapr.Client/1.19.1` and `Dapr.Protos/1.19.1`:

```bash
dnx dotnet-inspect -y -- diff --package Dapr.Protos@1.19.0..1.19.1 -v q -n 25
dnx dotnet-inspect -y -- diff --package Dapr.Client@1.19.0..1.19.1 -v q -n 25
dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net11.0/Hexalith.EventStore.PayloadProtection.Tests.dll
dotnet build tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
QUALIFICATION_DAPRD=/tmp/platform-dapr-1191/daprd HEXALITH_PP_KIND=/usr/local/bin/kind dotnet tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.dll -trait 'Lane=KubernetesCrypto' -explicit only -failSkips -result-trx /tmp/story87-sdk1191-kubernetes-crypto.trx
dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -class Hexalith.EventStore.Server.Tests.Configuration.PayloadProtectionRegistrationTests
node scripts/payload-protection/verify-golden-vectors.mjs
python3 scripts/payload-protection/verify-golden-vectors.py
```

All three builds passed with zero warnings/errors. The core suite passed **1,245/1,245** (22.238 s); the isolated crypto lane passed **14/14** (120.815 s); actual Server omitted/Disabled registration passed **2/2** (0.116 s), with zero failures/skips/not-run cases. The TRX independently records 14 executed/passed and zero failed/not-executed. The lane used kind 0.31.0 and the unchanged node image and runtime lock; daprd SHA-256 was `b1ece5da76674bf6e15126aeb019fa58e444b5b8edf4d0ac59e32df895ae8fd2`. `kind get clusters` reported no clusters afterward; both lane containers were removed and the five pre-existing running containers remained. The lane verifies real persisted wrapped-key/lifecycle/index state through Dapr, auth/fault outcomes, retained reads and rotation under the new authority. It does not qualify the generic Server persistence/snapshot matrix or the target cluster. Node/Python passed V001–V003 with unchanged hashes; their 135 future vectors remain unexecuted.

The bounded 8.12 prerequisite is now checked. **8.7 stays `in-progress`**: target Platform custody/cluster qualification, 3.21 and PF-02/shared-state/fleet/restore/history/retirement obligations remain open. Enabled registration continues to refuse before service resolution. No deployment, release, infrastructure change to a shared cluster or G5 acceptance is inferred. The task-owned Aspire baseline was inspected (13 Running, 16 Waiting, one Starting) and stopped before source edits; no all-resources-ready claim is made.

Local scratch evidence is `/tmp/story87-sdk1191-{core,live,server}-build.log`, `/tmp/story87-sdk1191-core-tests.log`, `/tmp/story87-sdk1191-server-focused.log`, `/tmp/story87-sdk1191-kubernetes-crypto-tests.log`, `/tmp/story87-sdk1191-kubernetes-crypto.trx`, `/tmp/story87-sdk1191-{protos,client}-api-diff.log` and `/tmp/story87-sdk1191-{node,python}-goldens.log`. It is not hosted CI or target qualification evidence.

### Prerequisite review — 2026-11-26

The review used EventStore `82c9d21dc26081a49e453c3c2cd792b3f6b1dbd2`, Builds gitlink `62876129eaa035e78bd0324419231f07d43a07b8` and Platform gitlink `6046e6f15d220b84a12488178cd1114778e7e81b`. The committed Platform owning checkout at `80a60039b46ea6bdccd9eeac5091551bc59643fa` records the same relevant tracker states. The EventStore tracker shows 3.21 and 8.7 in progress, 8.12 done for the bounded handoff, and 8.8–8.11 in backlog. The completed capacity and Dapr error-outcome slices supply their existing evidence. [EventStore tracker](../../../archive-v6/sprint-status.yaml) · [Capacity](../../../../implementation-artifacts/spec-payload-protection-capacity-fixes.md) · [Dapr error outcomes](../../../../implementation-artifacts/spec-dapr-crypto-error-outcomes.md) · [Platform tracker at the gitlink](../../../../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/sprint-status.yaml)

| Prerequisite | State and required evidence |
| --- | --- |
| **3.21 runtime and broker** | EventStore completed the approved D5 intake for runtime/control plane and embedded components-contrib 1.19.2, CLI and .NET SDK 1.19.1. The latest retained broker run is still candidate-02 at 20/24, technical FAIL, selected broker null. **Platform Story 4.17** must accept the 1.19.2 candidate request and obtain separate authority for the exact 24-vector attempt. It needs supported remediation and full results, including RabbitMQ NACK/pressure and missing bindings, both credential rotations, Kafka pressure, and composed workload and restore proof. **EventStore 3.21** owns input admission and Dapr assertions against that exact candidate. **Builds** owns pin adoption. The **deployment owner** owes production AD-26 selection and accepted 5.7/3.19 receipt bindings. The 4.16 protected-write capability remains unresolved. [3.21 intake](../../epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md#1192-candidate-intake--2026-11-25) · [D5 and AD-26 disposition](../../../sprint-change-proposal-2026-11-25.md#71-approval-record) |
| **PF-02 shared state** | Story 8.5's retained isolated PostgreSQL v2 lane uses daprd 1.18.7. The bounded 8.12 fixture uses daprd 1.19.1 and the same PostgreSQL image and fixed component-name prefix. The single-client startup probe leaves cross-app visibility open. EventStore can extend the existing isolated 1.19.1 evidence before a target has been selected. **Platform/Operations** must supply the exact target runtime, component/configuration identity, shared key prefix, app scopes and state namespace. **EventStore 8.7 and Operations** must bind the PF-02 result to that profile, including strong reads, ETags, conditional create, atomic catalog/authority/lease/key/index transactions and TTL. Then 8.7 can pin the qualified profile for readiness and qualify fleet, fence and restore behavior. [Lifecycle amendment §7](../../../archive-v6/implementation/spec-8-5-lifecycle-protocol-amendment.md#7-required-implementation-checks) · [8.5 verification](story-policy-and-key-lifecycle-mechanics-plan.md#verification) |
| **Target Platform custody and cluster** | Platform 4.5 records isolated 1.19.2 Helm qualification. Its 4.9, 4.16 and 4.22 remain backlog, and the inspected Platform revisions contain no accepted target payload KEK custody record. **Platform custody and deployment owners** must record an exact approved target rehearsal bundle covering dedicated immutable/versioned Secrets, component and workload identity, runtime/provisioner RBAC, sidecar injection/API-token authentication, encryption at rest, Secret/etcd backup and restore, and rotation with retained-version reads and old-key retirement. If the selected tuple differs from revision 4, the **EventStore owner and Security** must reconcile the approved crypto subject and requalify it before Server admission. [Bounded 8.12 evidence](story-dapr-kubernetes-cryptography-and-wrapped-key-conformance-plan.md) · [Approved Platform handoff](../../../sprint-change-proposal-2026-11-08.md#p7--platform-operations-documentation-and-unchanged-ux) |

For 3.21 re-entry, **EventStore's 3.21 owner** needs a supported Kafka Produce rejection witness with exact-ID Dapr readback, and a rotation witness joining the stale publisher and credential generation to the broker-observed principal and applied ACL. **Platform 4.17** needs the admitted 1.19.2 source/lock/configuration, including the released RabbitMQ NACK fix, and supported delivery of the RabbitMQ publish-failure and mandatory-return fixes before the full attempt. Any different Kafka guarantee or test predicate needs a separately approved decision. [3.21 result and engineering dependencies](../../epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md#platform-result-reconciliation--2026-11-13)

The selected local slice is the two-app PF-02 check. Story 8.7 remains in progress and generic Enabled registration continues to refuse. G5 is pending until **EventStore Story 8.11** records the required authenticated approvals at the exact provider package or source revision, with Server, packaged consumer, Parties parity and rollback evidence. The required roles are EventStore, Security, Release, Operations, the Parties maintainer and Test/Vector review. The Parties tracker and deferred-work ledger at `9bb45df43669c7a225aad799fcf088d37d86bcfe` show its Story 8.7 blocked and DW-97 open. [Story 8.11 acceptance](../../../archive-v6/epics.md#story-811-g5-evidence-and-approval-closure)

### Isolated two-app PF-02 verification — 2026-11-26

The test starts a state-only Dapr sidecar beside the primary. Dapr metadata identifies both app IDs independently. Both clients use the lock-verified daprd 1.19.1 executable, SDK 1.19.1, the revision 4 state authority and the same fixture-owned `statestore` (`state.postgresql:v2`, `keyPrefix: name`). The existing capability probe runs through each client for conditional create, CAS, conditional delete, rollback and TTL. The new case then reads the same bytes and ETag immediately across app IDs, uses one sidecar's ETag for a successful transaction on the other, and checks both clients' readback after a stale write. It requires the updated bytes and ETag, the committed companion, and absence of the rolled-back companion.

The local component profile uses PostgreSQL image `postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636` and kind 0.31.0 with node digest `sha256:452d707d4862f52530247495d180205e029056831160e22870e37e3f6c1ac31f`. Daprd SHA-256 is `b1ece5da76674bf6e15126aeb019fa58e444b5b8edf4d0ac59e32df895ae8fd2`; the existing [1.19.1 lock](../../../../../deploy/dapr/qualification/runtime-lock-1.19.1.json) is `5bce69c02c7aee8e3ec37003186a7e602ef25adb2c2808137302b0f4a908ca58`.

Pre-edit AppHost baseline ran from the EventStore root:

```bash
run-with-temp aspire start --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --format Json
aspire describe --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --format Json
aspire stop --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj
aspire ps --format Json
```

The description showed 13 Running, 16 Waiting and one Starting resource. The task-owned AppHost stopped successfully and the final process listing was empty.

The tested working tree is EventStore HEAD `82c9d21dc26081a49e453c3c2cd792b3f6b1dbd2` plus the following uncommitted test sources. The source-mode build used the Builds gitlink above and Commons gitlink `59c22162e6b54a39864dbc5f0ba76056045a411f`.

| Test source under `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/` | SHA-256 |
| --- | --- |
| `KubernetesCryptoFixture.cs` | `af26f7adbeebe83923b3cd20b5c10f969d907879abe8e32fff8288dbad0315a9` |
| `KubernetesCryptoStatePeer.cs` | `e48acb645a31f27ac878050f67b2e59e4483dd863d6617efb7a2d8fa7b0d0ab4` |
| `PayloadProtectionKubernetesCryptoLiveTests.cs` | `81f68347b64a96f41610e29f73dd5385212e1e915595085a245a00492035020f` |

```bash
run-with-temp bash -s <<'BASH'
set -euo pipefail
evidence_dir="$HOME/.cache/hexalith/eventstore/story-8-7-pf02"
mkdir -p "$evidence_dir"
ln -s "$PWD/Hexalith.EventStore.slnx" "$TMPDIR/Hexalith.EventStore.slnx"
ln -s "$PWD/deploy" "$TMPDIR/deploy"
dotnet build tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj \
  --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --artifacts-path "$TMPDIR/artifacts" \
  2>&1 | tee "$evidence_dir/build.log"
QUALIFICATION_DAPRD="$HOME/.dapr/bin/daprd" HEXALITH_PP_KIND="$(command -v kind)" \
  dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/debug/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.dll" \
  -trait Lane=KubernetesCrypto -explicit only -failSkips -result-trx "$evidence_dir/kubernetes-crypto.trx" \
  2>&1 | tee "$evidence_dir/kubernetes-crypto.log"
BASH
```

- The final .NET SDK 11.0.100 source-mode build exited 0 with zero warnings and errors. The explicit lane exited 0 after **132.688 s**, with **15 passed, zero failures, errors, skips or not-run**. The TRX records 15 executed and passed, including `SharedPostgresqlStateUsesTheSameEtagsAcrossAppsAndRollsBackStaleTransactions` in **4.585 s**. The restored graph resolves `Dapr.Client/1.19.1` and `Dapr.Protos/1.19.1`.
- Local process readback observed two simultaneous sidecars with distinct HTTP and gRPC ports and observed the peer exit while the primary still ran. Post-run checks found no lane-owned containers, sidecars or kind clusters. Build, execution, TRX and cleanup logs are under `/home/administrator/.cache/hexalith/eventstore/story-8-7-pf02/`. Hosted CI remains unrun for this change.
- This completes the isolated cross-app assertion. Target PF-02, the exact state profile admission, fleet and restore proof, enabled Server persistence/snapshot integration and G5 remain open.

### Dapr 1.19.2 qualification readback — 2026-12-05

Story 8.7 remains `in-progress`. The neutral backend, the bounded 8.12 handoff on 1.19.1, and the isolated two-app PF-02 check are already implemented. Neither of the two approved 1.19.2 isolated attempts qualified the successor. Both launchers exited `1` without a pass receipt. The retained failure output does not establish a case-level cause or prove in-lane cleanup. Both outer orchestration records report the dedicated workers were powered off and discarded. Each approval binds its own older build manifest and neither covers the diagnostics rebuild.

The newer build is **compiled only**. Manifest SHA-256 `905a27c25095b868940570beb5889cd53eab76f115e5d7bffd5b54324d4854f3` binds bundle SHA-256 `7839c32aa1d2edf5319f54e9ef31d7c969763562bd6370e6695dec3d8fad1f1f`. The retained build log reports zero warnings/errors and its offline record reports 20 tests passed. A fresh readback of `eventstore-8-7-isolated-candidate-failure-summary` under `~/Downloads` verified `sha256sum -c SHA256SUMS` (6 files), all 278 ZIP entries against the manifest, and exact membership of all 15 discovered cases. That rebuild is a distinct artifact from the qualification files in the current worktree. Discovery executed no live cases and its prospective authority does not replace approved revision 4.

From the EventStore root, `run-with-temp python3 -B -m unittest discover -s tools/tests -p test_payload_crypto_1192.py` passed 14/14 on the existing worktree files. `node scripts/payload-protection/verify-golden-vectors.mjs` and `python3 -B scripts/payload-protection/verify-golden-vectors.py` each passed V001–V003. The 135 future vectors were not executed. No new build, live qualification, CI or cluster operation ran during this readback.

The next isolated step is to bind a fresh dedicated worker and obtain single-attempt approval for the exact diagnostics build. Even a passing result would not substitute for the accepted runtime/Builds tuple under 3.21, target Platform custody and PF-02 state qualification, or fleet/restore proof and authorization for Server wiring. The [3.21 Phase B ledger](../../../../implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md#phase-b-non-promoting-approval-request--missing-input-ledger--2026-12-05) records 12/12 Kafka Phase A technical checks passing, with Phase B still `BLOCKED_NOT_FOR_EXECUTION`. Enabled Server registration remains closed.


## Migrated epic acceptance criteria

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

## Prior builds


### spec-8-7-on-premises-backend-amendment.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-7-on-premises-backend-amendment.md

# Proposed on-premises payload-key backend

The owner selected option 2, “On-premises backend — revise the Azure dependency with Hexalith.Platform,” on 2026-11-07. The owner subsequently selected option 1, “Qualify OpenBao software keys; accept changing the hardware-custody requirement,” then approved the finalized specification and supplement with “approve and stop.” The software-key policy and implementation-plan decisions are recorded below. No infrastructure changes were authorized. Epic 8 remains post-MVP unless separately rescheduled.

## Recorded custody decision

The original approved profile requires non-exportable **hardware-protected** RSA-3072 keys. The owner accepted qualifying **software-managed OpenBao keys** for the new on-premises path, including the broader recovery boundary of an OpenBao host/storage administrator. This decision does not attest a deployed provider, hardware equivalence or completed conformance.

The following complete supplement is approved for the scoped EventStore work on a later resume. Its exact normative bytes remain unchanged by recording approval.

<!-- HX-PP-ONPREM-CANDIDATE-BEGIN -->

## 1. Scope and dependency replacement

Replace only the Azure-specific production prerequisite for the on-premises Story 8.7 path with a proposed **Platform/EventStore on-premises backend contract and real-service conformance prerequisite**. Do not mark Azure Story 8.6 complete or reuse its sprint key. Its adapter, approved exception and evidence remain retained and deferred. The new prerequisite and the existing capacity/index/erasure-memory work must complete before shared-engine host wiring.

Preserve Story 8.1's normative bytes, v2 envelope/AAD/goldens and Story 8.4 compatibility. Preserve Story 8.5 lifecycle safety; bind the new profile to its own approval identity. Approval must bind this supplement's final digest. Its precedence is limited to the following:

| Existing subject | On-premises supplement |
|---|---|
| Base 5.1 package graph | Put the neutral Dapr backend in the existing core; no Platform/provider assembly dependency or third adapter package. |
| Base 5.2/5.3 closed configuration and mode matrix | Add only explicit `PlatformCustody` backend selection and the closed subsection below. Existing Disabled, LocalDevelopment, Azure and write-mode rules remain. |
| Base 11.1–11.3, Azure options/probe and custody | Apply this software RSA/OpenBao/Dapr profile only when PlatformCustody is selected. Azure selection retains its existing approved profile and exception. |
| Base 11.4–11.6 and backend-specific 15.x vectors | Replace Azure resources, workload identity, native failures and custody observations with exact on-premises equivalents; retain failure, confidentiality and persisted-evidence obligations. |
| Base 10/13 lifecycle, fleet, restore and rollback | Retain monotonic state and all safety rules; new authorization must bind this supplement. No automatic migration or rollback of predecessor authority. |
| Base 16 and Epic 8 successor gates | Qualified on-premises conformance replaces the Azure prerequisite for this path only. Azure 8.6 remains incomplete/deferred; release/G5 and capacity gates remain. |

Let `E` be the predecessor effective lifecycle digest `eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9` and `P` this supplement's normative digest. The proposed on-premises authority is SHA-256 of ASCII `HXPA`, byte `02`, decoded 32-byte `E`, then decoded 32-byte `P`. The final approval must bind both `P` and this derived digest. Do not stamp existing records with it or claim predecessor approval covers the new profile. Existing generic-authority state requires a separately approved generation transition; until then, admission fails closed. Existing interaction histories retain their own authority and read behavior.

Represent selection with an internal closed `PayloadProtectionAuthorityProfile`: preserve the predecessor preset for existing/Azure paths; only explicit approved PlatformCustody selection uses the new digest. Thread that profile through the state codec, lease/deployment/reservation coordinators and reconciler instead of globally replacing `PayloadProtectionStateKeys.AuthorityDigest`. Configuration cannot supply an arbitrary authority digest. Refuse a root already bound to an incompatible authority; do not silently rewrite or migrate it.

## 2. Ownership and transport

EventStore owns the provider-neutral engine, occurrence identity, key-record lifecycle, typed failure mapping and Server persistence. Platform owns the on-premises infrastructure component, provider identity, credentials, TLS, network, key administration, custody, backup/restore and composed deployment at `192.168.1.30`.

Add a provider-neutral Dapr binding backend inside the existing engine/core sources, using their existing `Dapr.Client` dependency. Propose the explicit configuration choice `Backend=PlatformCustody`. Provider endpoints, native credentials and provider libraries remain inside Platform's infrastructure boundary. EventStore resolves one installed logical binding and installation/profile identity; there is no direct HTTP/OpenBao fallback.

The only fields in `EventStore:PayloadProtection:PlatformCustody` are `BindingName` (1–128 ASCII lowercase letters/digits/hyphens, matching the installed binding), `InstallationId` (1–128 canonical ASCII letters/digits/dot/underscore/hyphen), and `ProfileSha256` (64 lowercase hex characters). All are required when this backend is enabled. Unknown fields fail validation; none carries credentials or a provider address. Omitted/Disabled registration never resolves or contacts this backend. Enabled mode requires the real installed binding, qualified profile, shared PF-02 state namespace and current fleet/fence authority, including in Development.

Extend compatible Platform custody transport/authority primitives rather than creating a new module server, CLI or duplicate custody system. Existing interaction-specific DTOs must not be reinterpreted as generic backend responses. Define the smallest versioned neutral contract in EventStore Contracts if a shared wire contract is needed; Platform depends inward on it. Do not create a dependency from EventStore into Platform assemblies or a third adapter NuGet package.

## 3. Proposed software-custody profile

Use a dedicated, provider-generated OpenBao Transit **rsa-3072** KEK with remote RSA-OAEP using SHA-256/MGF1-SHA-256. Require `exportable=false`, `allow_plaintext_backup=false`, imported/derived/convergent keys rejected, and runtime grants limited to exact existing-key metadata/encrypt/decrypt operations. No runtime create/upsert, export, backup, restore, rotation, trim, delete or signing rights. Provisioning is a separate identity and task.

OpenBao **2.6.2** is the candidate version present in Platform's prepared assets, not a deployment or newest-release claim. Qualify the exact source, image digest, policy and API behavior before selection. Use a dedicated recoverable payload-key custody profile with retained historical versions. Do not repurpose ordinary application secrets or the existing derived AES erasure-root keys.

Do not adopt the prepared erasure-root store's `DurabilityPolicy.None` or no-backup policy. Platform must qualify backup membership, restoration, private trust, identity renewal and retained-key obligations for this separate profile. Native key export flags do not prove that storage backups, administrators or process memory cannot recover a software KEK. Online invalidation is not proof of all-copy destruction.

## 4. Operations and persisted identities

Add versioned request/response/profile contracts under `Hexalith.EventStore.Contracts/Security`, with one type per file and a source-generated JSON context. The closed operation set is `Profile`, `Wrap`, `WrapExact`, `Unwrap`, `Lookup`. Requests bind protocol version 1, canonical ULID operation/request IDs, installed identity/profile digest, optional exact provider version (at most 1,024 UTF-8 bytes), and operation-specific owned bytes. Requests/responses are bounded to 16 KiB decoded JSON; wrap inputs/unwrap outputs are exactly 32 bytes, wrapped RSA bytes exactly 384. Reject extra fields, unknown operations/outcomes, mismatched request/installation/profile identities and unexpected byte fields before consuming output. Profile/Lookup carry no key bytes; WrapExact/Unwrap require an exact version; Wrap selects its version through the fresh Profile operation.

Responses bind the same request and the SHA-256 of its exact encoded bytes, carry only the seven existing backend outcome equivalents, optional exact version/owned bytes, and bounded retry delay. A successful Profile response additionally states software RSA-3072, export/backup/import/derivation/convergence flags, the current exact version and supported operations. It is a fresh authenticated observation, never an authority grant or cached readiness claim. Request/response formatting must not expose byte or provider fields.

Reuse Platform's installed current-authorization/transport metadata and admission primitives; do not invent substitute signatures or treat transport receipt as native completion. Validate provider/key identity and current lifecycle/fleet authority before native admission. Caller-provided provider paths never select a key.

New wraps first select a fresh qualified current version, then send that explicit version. Rewrap sends its retained exact target; historical unwrap uses only the recorded version. Rotation races may fail closed and never redirect to another version.

Keep wrapped-key bytes within the existing 512-byte bound. For RSA-3072, validate a canonical native versioned carrier, decode its 384-byte RSA ciphertext and retain that plus an opaque exact installation/key/version identity in key state. Reconstruct the native carrier only from this validated pair. Native framing/version disagreement is a consistency failure. No provider URI, version or ciphertext enters public metadata or immutable v2 AAD.

## 5. Ambiguity, budgets and diagnostics

Reuse the existing closed backend outcomes. A denied/missing key or an absent local cache/journal entry cannot prove that a wrap never occurred. Native response loss remains `Ambiguous` unless durable exact-original evidence resolves it. Do not fabricate native idempotency. Lookup never resends a mutation or returns a previously delivered plaintext key.

Authenticated explicit native authorization refusal maps to `Denied`. Fresh exact-key/version metadata can establish `Missing`; it never proves operation absence. Validated lifecycle evidence alone establishes `Invalidated`. Profile/carrier/response disagreement maps to `ConsistencyMismatch`. `Unavailable` for a mutation requires evidence that no native effect was sent/completed; all other uncertain mutation transport/server failures remain `Ambiguous`. Never classify by provider error-message text. Unrecognized read failures return bounded unavailability with no plaintext result. Retry delays remain subordinate to the existing total budget.

Use one enclosing operation budget across engine, Dapr, component and native service, with no multiplied automatic retries or redirects. Confirm cancellation and actual I/O/buffer completion before releasing sensitive ownership. Clear owned key/request/response buffers; qualify remaining Dapr/runtime/native copies and diagnostic channels. Provider errors, endpoints, ciphertext and keys never become public errors, logs or metrics.

## 6. Qualification and transition gates

Before accepting this replacement prerequisite, run an isolated real OpenBao + real Dapr lane. Assert persisted wrapped-key records, exact provider versions, fences, leases and lifecycle state. Cover rotation with historical unwrap, exact-target rewrap, missing/denied/sealed/unavailable service, restart, response loss, budget/cancellation, tenant substitution, restore monotonicity and diagnostic sentinels. Test mocks establish classification only. Native RSA compatibility alone cannot establish custody or actor persistence.

After backend and capacity qualification, Story 8.7 retains its event-batch atomicity, snapshot, completion/reconciliation, every-read-path and rollback tests with real persisted backend evidence. Disabled/omitted registration retains exactly one no-op and contacts no provider. No enabled failure downgrades to plaintext, LocalDevelopment, Azure or another component.

Keep the 14-package release manifest and both existing future projects non-packable. Story 8.8 must separately reconcile its previous engine/Azure pair-release requirement with an on-premises release path before publication. No production deployment, key mutation, Parties migration or G5 closure follows from this proposal.

## 7. Implementation sequence and ownership

1. EventStore: add `PayloadKeyBackendRequest.cs`, `PayloadKeyBackendResponse.cs`, `PayloadKeyBackendProfile.cs`, operation/outcome enums and JSON context under Contracts/Security; add strict codecs, `DaprPayloadProtectionBackend.cs` and closed options/validation under the existing core. Verify neutral transport, no-op preservation, bounds, identity checks, cancellation and safe diagnostics before any host wiring.
2. Platform-owned prerequisite: extend `infrastructure/Hexalith.Platform.Custody.Dapr/BindingService.cs` and add a dedicated RSA payload-key implementation beside `OpenBaoNativeOperations.cs`, preserving existing operations. Qualify the new contract under `infrastructure/Hexalith.Platform.Custody.Dapr.Tests/`. This is an owning-repository handoff; approval of EventStore work alone does not authorize Platform edits, provisioning or live cluster use.
3. EventStore: extend the isolated real-Dapr lane with the approved component and dedicated disposable OpenBao profile. Record commands/results and source/profile identities in the owning spec and CI artifacts. Production network/backup/custody acceptance still belongs to Platform; local containers cannot attest the target cluster.
4. Complete the existing capacity/index/erasure-memory prerequisite under its own approved authority. Only then generalize Server's occurrence/completion hooks and run the full persistence/read/rollback matrix. Retain the closed shared namespace, host-incarnation, restore-identity and legacy-history obligations already recorded in deferred work.

Specification approval can start the independent EventStore contract/backend phase. Backend qualification, capacity completion and separately scoped Platform work remain explicit conditions before Server host wiring. Do not mark Story 8.7 done after only this first phase.

### Verification commands after implementation

Run these commands from the EventStore root, with source-mode Debug assets. Each built test assembly runs independently. Add contract coverage in `tests/Hexalith.EventStore.Contracts.Tests/Security/PayloadKeyBackendContractTests.cs` and transport/mode coverage in `tests/Hexalith.EventStore.PayloadProtection.Tests/DaprPayloadProtectionBackendTests.cs`; run the full owning unit projects, preserving all existing coverage.

```bash
dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll
dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll
node scripts/payload-protection/verify-golden-vectors.mjs
python3 scripts/payload-protection/verify-golden-vectors.py
```

After the Platform prerequisite is available, add `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/OpenBaoBackendConformanceTests.cs`, using a dedicated disposable OpenBao store and real Dapr component; require all selected conformance cases to execute with zero skips. After capacity/backend acceptance, rebuild and run Server.Tests and Server.LiveSidecar.Tests individually, including existing persistence/snapshot/readability regressions and the new integration cases. Record exact live commands and qualified component identities when the component exists; no simulated command or current success is asserted here.

<!-- HX-PP-ONPREM-CANDIDATE-END -->

## Existing Platform seams and limits

- [Production composition](../../../../../references/Hexalith.Platform/src/Hexalith.Platform.Protection/Fr34ProductionComposition.cs) and [occurrence key provider](../../../../../references/Hexalith.Platform/src/Hexalith.Platform.Protection/ErasureRootOccurrenceKeyProvider.cs) connect Platform custody to the separate interaction engine.
- [Dapr custody invoker](../../../../../references/Hexalith.Platform/src/Hexalith.Platform.Secrets.Runtime/CustodyBindingDaprInvoker.cs) supplies existing logical-binding/current-authority/transport patterns; it has no default production binding.
- [Native OpenBao component](../../../../../references/Hexalith.Platform/infrastructure/Hexalith.Platform.Custody.Dapr/OpenBaoNativeOperations.cs) shows the provider boundary. Its AES-specific operations are not the proposed RSA backend.
- [Prepared erasure-root deployment](../../../../../references/Hexalith.Platform/deploy/erasure-root/README.md) is unapplied and has an explicit all-copy blocker. Its AES/no-backup profile is not adopted here.
- [Staging foundation](../../../../../references/Hexalith.Platform/eng/staging-foundation/README.md) and [staging secrets preparation](../../../../../references/Hexalith.Platform/eng/staging-secrets/APPROVAL-PACKAGE.md) retain their own missing inputs and execution gates. The target address does not establish readiness.

The Platform revision above is the observed checkout, distinct from the EventStore-recorded gitlink. Neither was changed or updated for this investigation. Future conformance must bind one selected clean source graph; these observations are not deployed evidence.

## Primary-source checks

OpenBao documents RSA-3072 and OAEP/SHA-256 support. This supports investigating the proposed algorithm, not its custody qualification. [Transit engine](https://openbao.org/docs/secrets/transit/).

The 2.6.2 source exposes explicit encryption `key_version` and version-bearing ciphertext responses; the adapter must qualify the exact carrier rather than assuming interchangeability with Azure. [Encryption API source](https://github.com/openbao/openbao/blob/v2.6.2/builtin/logical/transit/path_encrypt.go), [decryption API source](https://github.com/openbao/openbao/blob/v2.6.2/builtin/logical/transit/path_decrypt.go).

PKCS#11 auto-unseal protects OpenBao's root-key unsealing mechanism. It does not by itself establish that each Transit private-key operation remains inside hardware. [Seal mechanism](https://openbao.org/docs/next/configuration/seal/pkcs11/). No development/next-only feature is selected by this candidate.

## Planning validation — 2026-11-07

Document links and context paths resolve; draft/pending states and marker uniqueness pass. Whitespace checks pass for both planning files. The unchanged base normative digest is `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`. The candidate digest above covers exact UTF-8/LF bytes between its begin/end marker lines, excluding those lines. No runtime test, CI, cluster access or remote mutation ran. Concurrent changes outside these two documents were preserved.

Self-review: product choices are resolved. The proposed first phase changes local EventStore Contracts/core code, tests and planning documents; it introduces public neutral wire DTOs and an internal Dapr backend/authority profile. No migration, data deletion, external key operation, Platform edit or deployment is authorized by that phase. Provider/capacity qualifications are explicit later dependencies, not inferred successes. The main build spec stays `draft` until Checkpoint 1 approval.

## Checkpoint 1 approval — 2026-11-07

After the finalized spec and complete supplement were presented, the interactive project owner answered **“approve and stop.”** This approval binds normative SHA-256 `43fc3400f9e01662eac5ad945407711d0d24a744685e92cef203c2162106e2d3` and proposed effective authority SHA-256 `835f96ca5b4253f0598712a40773df468f02bd48f518eb0313794addfdc9b180`. The associated spec's frozen-intent SHA-256 is `da45c41e7994a306295cb5bf1f3d0d6d55fb0861c5d72156173a5940ae316f55`; approval was recorded at EventStore revision `18011dc30de568d865458d85bfa8ff762c5ea258`.

The spec is now `ready-for-dev`; implementation is authorized only within the supplement's existing scope on a later explicit resume. This run stops before implementation. Platform edits, provisioning, live cluster/key operations, capacity-authority changes, conformance closure and Server host wiring retain their stated separate conditions. This is one interactive owner's decision, not independent role reviews or production acceptance.

## Implementation resume — 2026-11-07

The owner's later `$bmad-build 8.7` invocation resumed the authorized EventStore Contracts/backend phase. Neutral wire contracts/codecs, Dapr transport, closed options/authority profiles and first-phase tests are implemented. Enabled registration deliberately refuses activation before hosted services until the separately scoped prerequisites are satisfied. The [owning spec](story-server-persistence-and-snapshot-integration-plan.md) records exact commands and results; the story remains `in-progress`. Platform implementation/conformance, capacity work and Server host wiring remain pending. The normative supplement, frozen intent and derived authority digests were reverified unchanged; this progress note grants no new authority.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR37 in the approved v6 planning sources.
- R2 — NFR1 in the approved v6 planning sources.
- R3 — NFR2 in the approved v6 planning sources.
- R6 — NFR7 in the approved v6 planning sources.
- R10 — NFR16 in the approved v6 planning sources.
- R12 — NFR19 in the approved v6 planning sources.
