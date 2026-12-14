---
title: 5.14 Authenticated fallback and Dapr framework-route protection
type: feature
created: '2026-10-29'
status: in-progress
review: quick
review_source: pinned
lenses_ran: [quick]
route: dispatch
review_loop_iteration: 0
story_id: '5.14'
story_key: 5-14-authenticated-fallback-and-dapr-framework-route-protection
planning_baseline: 5945ba8b3575f76597075e460bb9a973453272ea
baseline_commit: 5945ba8b3575f76597075e460bb9a973453272ea
baseline_revision: 53fd020f1ce1820fe2a1812911c2f3cc3bfd9b25
context:
- _bmad-output/initiative-eventstore/archive-v6/implementation/epic-5-context.md
- _bmad-output/project-context.md
ticket: 14
v6_key: 5-14-authenticated-fallback-and-dapr-framework-route-protection
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Hosts admit unclassified HTTP endpoints; Operations trusts caller headers and unvalidated bearers. Channel authentication alone cannot stop peer actor invocation.

**Approach:** Share strict endpoint classification, named scheme-bound policies and denying fallback. Protect framework deliveries and independently validate Operations credentials before effects.

**Scope decision (2026-10-29, user: "apply recommended"):** Implement EventStore-owned host policies and Operations credential validation first. Actor execution-context/protocol qualification, resumable audit and cross-owner conformance remain explicit parent-story blockers. This milestone does not establish peer-actor safety or complete Story 5.14.

**Issuer decision (2026-10-29, user: "apply recommended"):** Reject enabling the embedded workload authority on conforming hosts. Retain its bootstrap only in explicitly nonconforming Development fixtures; those fixtures grant no host conformance or production authority. Add no anonymous issuer exception.

## Boundaries & Constraints

**Always:** Deny unclassified endpoints even with valid credentials. Channel identity never satisfies fallback/human policies. Require actual channel tokens, including Development. Preserve catalog/tenant guards, attribution and SDK header ownership. Each operation admits one kind; existing Operations relay routes remain human-only. Anonymous probes match exactly.

**Never:** Invent trust or anonymous exceptions; change capture/acknowledgment semantics, dependencies or submodules; claim unproven readiness/completion. UI conformance awaits reconciliation with settled PRD guidance; Tenants changes belong to its owner.

## I/O & Edge-Case Matrix

| Scenario | Input | Behavior | Failure boundary |
| --- | --- | --- | --- |
| Unclassified route | Anonymous, human, workload or channel caller | Deny; inventory fails | Before handler |
| Framework delivery | Valid receiver token | Named channel policy admits | Missing/duplicate/wrong token denies before activation |
| Operations relay | Valid human, permitted operation and tenant | Preserve validated identity | Forged caller, invalid/mixed/wrong-kind credentials deny before state |
| Probes | Exact health/alive/ready route | Anonymous, support-safe response | Similar prefixes get no exemption |
| New endpoint | Missing policy or effective scheme | Inventory fails | Never silently classified |

</frozen-after-approval>

## Approved Planning Alignment — 2026-11-09

The owner approved the [readiness-recovery proposal](../../../sprint-change-proposal-2026-11-09-readiness-recovery.md) with “approve”. This dated parent-story alignment leaves the frozen milestone intent, its implementation and recorded test results unchanged.

PRD NFR1 already permits the explicitly enumerated, data-free UI-host asset/callback exception class; AD-16 is reconciled to it in the same planning change. Interactive UI-host conformance requires exact endpoint inventories and real-host tests under that contract. These hosts remain outside the canonical MVP production profile until human login exists. Tenants changes remain with its repository owner.

Given the interactive UI hosts, when endpoint metadata and real host pipelines are evaluated, then only explicitly enumerated NFR1-compliant probe, static-framework-asset and authentication-protocol-callback endpoints may be anonymous; all protected UI, API and tenant/operational/user-data surfaces retain authorization. Unexpected anonymous metadata, unnamed policies, prefix/wildcard exemptions and cross-host leakage fail conformance. Valid lawful controls remain functional. Missing human login or unqualified exception inventories cannot confer UI production eligibility or parent-story completion.

The parent-story metadata criterion now follows the exact NFR1/AD-16 exceptions by host type; non-UI hosts retain probes only. This plans future UI conformance work and implements no exception. The probes-only acceptance and results below describe the delivered non-UI milestone. Parent completion, actor-context/protocol qualification, resumable audit and cross-owner/UI conformance remain pending. Spec and tracker remain in progress; no new test result or production eligibility is claimed.

## Code Map

Prefixes: `S=src/Hexalith.EventStore`, `D=S.ServiceDefaults`, `O=S.Operations`, `SDK=S.DomainService`; suffixes expand the project name.

- `S/Extensions/ServiceCollectionExtensions.cs`: human DefaultPolicy, no fallback. `S/Program.cs`: actor policy exists; subscribe unnamed; Swagger uses middleware.
- `D/Authentication/EventStoreWorkloadAuthenticationExtensions.cs`: reuse policies; `DaprAppChannelToken.cs` admits tokenless Development; `WorkloadBindingAuthorityExtensions.cs` maps anonymous bootstrap.
- `SDK/EventStoreDomainServiceEndpointInventory.cs`: permits fallback-only/public routes. Reuse startup validation and framework anonymous-metadata removal.
- `O/Endpoints/DeadLetterOperationsEndpointExtensions.cs`: insecure `IsAuthorized`; `O/Actors/IDeadLetterDrainActor.cs`: unguarded protocol. Admin dead-letter services already forward bearer.

## Tasks & Acceptance

**Execution:**
- [x] `D/Authentication/EventStoreHttpHostSecurityExtensions.cs` and `EventStoreHttpEndpointInventory.cs` — add named human policy, denying fallback, resolved-scheme inventory and startup validation. Tighten shared channel authentication.
- [x] `D/Authentication/WorkloadBindingAuthorityExtensions.cs` and shared host validation — reject embedded issuer activation on conforming hosts; preserve bootstrap only in explicitly nonconforming Development fixtures, with startup and bootstrap controls.
- [x] `S/Program.cs`, controller authorization attributes, `S/OpenApi/{ErrorReferenceEndpoints,ApiVersionFallbackEndpoints}.cs` and SignalR mappings — classify existing surfaces, protect framework routes and Swagger middleware.
- [x] `S.Admin.Server.Host/Program.cs`, `S.Admin.Server/Configuration/ServiceCollectionExtensions.cs`, `samples/Hexalith.EventStore.Sample.Api/Program.cs`, `S.RestApi.Generators/RestApiControllerEmitter.cs` — adopt fallback/named scheme-bound policies.
- [x] `SDK/{EventStoreDomainServiceSecurityExtensions,EventStoreDomainServiceEndpointInventory}.cs` — tighten classification; retain canonical POST/catalog guards.
- [x] `O/Program.cs`, `O/Endpoints/DeadLetterOperationsEndpointExtensions.cs`, `O/Security/` — register shared authentication; enforce human operation/tenant/channel checks and validated downstream attribution. Remove caller-header authorization; preserve Admin relay and role mapping.
- [x] `tests/Hexalith.EventStore.{ServiceDefaults,Server,Admin.Server.Host,DomainService,Operations,Sample,RestApi.Generators}.Tests/HttpHostSecurityTests.cs` — exercise the matrix through real pipelines, late endpoints and mapping order. Preserve existing assertions using authenticated fixtures.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/HttpHostSecurityLiveTests.cs` — test framework routes with owned infrastructure/persisted state; report unqualified actor-peer paths separately.

**Acceptance Criteria:**
- Given each scoped host, when metadata is enumerated, then protected endpoints name policies/resolved schemes and only exact probes are anonymous.
- Given rejected traffic, when real pipelines execute, then downstream work is zero and persisted state unchanged; positive controls succeed.
- Given open external/actor/audit prerequisites, when reporting results, then preserve their failure status and incomplete parent story.

## Implementation Notes

The approved EventStore-owned milestone is implemented; the parent story remains **in progress**. No frozen intent was changed.

The December 6 resume is built for the bounded HTTP-host review fixes only. This status does not close the parent story or qualify unverified runtime paths.

- Shared HTTP security installs a named bearer-only human policy, an independently denying fallback, resolved single-scheme endpoint inventory, startup refusal for missing runtime enrollment, and request-time refusal of late unclassified endpoints. Only exact `/health`, `/alive`, and `/ready` paths are anonymous. Gateway, Admin API host, generated sample API, SDK, Operations, documentation middleware, SignalR, subscription discovery, delivery, and actor HTTP handlers adopt explicit classifications. SDK request-time validation also retains canonical POST catalog guards across endpoint replacement.
- Every environment requires an actual channel token. Embedded authority activation is rejected on conforming hosts; bootstrap survives only in explicitly flagged nonconforming Development fixtures and retains HTTPS/form/credential boundaries. Production and Staging refusal controls remain explicit; no conforming anonymous issuer exception was added.
- Operations independently validates the shared human JWT profile and existing Admin role mapping, checks channel proof and operation policy, rejects missing/duplicate/conflicting/noncanonical/reserved/unauthorized tenant scope before actor work, and derives action attribution from the validated subject. Caller app headers can only deny mismatches. Capture, delivery acknowledgment, Admin bearer forwarding, dependency versions, and submodules were not changed.
- Existing documentation/projection fixtures now present actual validated credentials. Embedded-issuer fixtures explicitly declare nonconforming Development while retaining Production receiver verification and signature, binding, expiry, revocation, HTTPS, and form negatives. Public/fallback exemption tests now assert strict refusal. Sample generated-action and gateway authentication fixtures explicitly isolate the independently tested catalog boundary through test-only seams; production catalog enforcement remains enabled. Admin role/tenant fixtures name their fake Bearer scheme; the real Admin host exercises the shared signed-JWT boundary.
- Actor execution-context/protocol qualification and peer-invocation restrictions, resumable audit, cross-owner conformance, and interactive UI guidance reconciliation remain open parent-story prerequisites. The earlier live run proves HTTP admission and actual Redis end-state on reused shared backends, not infrastructure ownership; it does not establish actor-peer safety or production readiness. Independent review remains pending at implementation handoff.

**Review pass 2 amendment (2026-10-30):** commit `79f6cf2f5` also landed ext-protection payload-protection/governance surface that 5.14 neither owns nor qualifies: `IAnchoredStateTransitionAuthority.ReadAdmittedOriginalAsync`, `IGovernanceScopeGuard.LookupOriginalAsync`, `InteractionOccurrenceSealedResult.SnapshotReplaySkeleton`, `IInteractionProtectionBindingProvider.IsCustodyPermanentlyLostAsync`/`ReadErasedSnapshotSkeletonAsync` and `DeletionConsumptionIdentity.RevocationBlockReceiptId`. The statement above that no new public runtime API was added applies to the HTTP-host protection work only. `DeadLetterActionRequest.RequestedBy` is carried to the actor boundary from the validated bearer subject but is not persisted or read by `DeadLetterDrainActor`; persistence belongs to the deferred actor-protocol and resumable-audit work.

## Spec Change Log

## Review Triage Log

### Resumed quick review (2026-12-06)

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| D-1 evidence on the executable Gateway and Operations hosts (R5/FR28, R8/NFR1/AD-16) | `medium` | defer | The owned live fixture builds a separate application and synthetic actor. Gateway checks denial status for discovery/health, while the Operations token-positive actor row uses POST and accepts any non-401 outcome. The existing evidence cannot establish unchanged durable state and no handler/actor work on both named hosts. This is a pre-existing parent-story evidence gap, not a regression in the reviewed test patch. |
| Fail-closed Operations identity-provider role mapping | `medium` | patch | The new count-route controls positively matched each IdP claim but only exercised denials via the separate explicit `eventstore:admin-role` branch. Added four signed non-admin controls covering `role`, both forms of `roles`, and `is_global_admin=false`. Each returns 403 with zero actor calls. |

### Review 1 (2026-10-29)

All three layers completed before triage. The parent reran the reviewers' actual HTTP probes: `/tmp/story514-parent-blind-probe.log` confirms empty inventory plus successful framework-alias, weakened-human-policy and inline-second-scheme bypasses; `/tmp/story514-parent-edge-probe.log` confirms anonymous topic execution at `/health`, alternate-scheme human execution and an unguarded canonical POST with empty method metadata. These are task-caused boundary defects, not actor-peer claims. Patch routes below add no public surface and correct demonstrated local states. Existing Admin-wide read behavior is documented in `AdminDeadLettersController.TryResolveTenantScope`; preserving it is relay compatibility, not a new platform-scope protocol or Story 2.14 conformance claim.

| Finding | Verdict / route | Verified evidence |
| --- | --- | --- |
| BH01 inline policy schemes | high / patch (with EC01) | Inventory reads only `IAuthorizeData`; ASP.NET also combines `AuthorizationPolicy` metadata. The parent reproduced channel-only execution on a purported Bearer route. |
| BH02 framework route aliases | high / patch (with EC03) | Exact route comparisons miss casing/trailing-slash aliases accepted by routing; the parent reproduced `/Dapr/config` executing without channel proof. |
| BH03 replaced human policy | high / patch | Later `PostConfigure` removes the human-kind assertion while retaining Bearer/authentication; startup passes and a workload-marked principal executes the human route in the parent probe. |
| BH04 unidentified bucket | high / patch | `TenantMatches` maps null retained tenants to `unidentified`; the new ordinary tenant-grant check admits that bucket to non-Admins. Restrict this existing privileged backlog scope without rewriting stored identities. |
| BH05 Admin-wide listing regression | medium / patch | The unchanged facade intentionally forwards no tenant for an Admin, but the new receiver rejects every absent tenant. Restore that existing independently Admin-authorized read; non-Admins still cannot omit scope. Corrected cataloged platform scope remains a separate parent prerequisite. |
| BH06 explicit role parity | high / patch (with EC05) | Admin transformation stops when any explicit role exists, and policies accept any matching explicit role. Receiver fallback after an invalid role can elevate, while first-role selection can wrongly deny a later valid role. |
| BH07 action body buffering | medium / patch | The new scope middleware buffers and parses the whole body before `MaxActionItems` validation, adding unbounded buffering relative to the operation's semantic limits. Bound declared and streaming bodies before parsing without changing capture semantics. |
| BH08 405 becomes 403 | low / reject | Reproduced only for a wrong-method request, with no handler execution. Strict denial of unclassified endpoints remains safe; ordinary SDK callers use declared verbs. Preserving the synthetic 405 endpoint would add a framework-specific exception beyond a direct correction for an uncommon debugging case. |
| BH09 generator migration guidance | medium / patch | Existing consumers using only `AddAuthorization()` lack the newly required named policy. Document registration and runtime enrollment; retain the runnable generated Sample host's positive/missing-credential controls and existing explicit missing-enrollment diagnostic. |
| BH10 issuer setup document | medium / patch | `docs/security/workload-binding-authority.md` still instructs enabling the embedded issuer on Production EventStore hosts, which this approved change now rejects. Correct the operational guidance; invent no external issuer enrollment. |
| EC01 inline policy schemes | high / patch (with BH01) | Parent probe independently confirms the combined inline policy admits an alternate human principal while Bearer fails. Validate every effective inline scheme as well as named policies. |
| EC02 topic at probe path | high / patch | Anonymous handling returns before framework classification; the parent probe executes a topic-marked `/health` handler without a token. Framework/topic classification must take precedence over probe exemption. |
| EC03 framework route aliases | high / patch (with BH02) | Same comparison defect as BH02. SDK-specific validation masks it for SDK hosts, but the shared host inventory still accepts the reachable aliases. |
| EC04 empty method metadata | high / patch | ASP.NET treats an empty method list as any method; the new canonical POST check treats it as no POST. Parent probe executes `/project` without a catalog guard. Correct both startup and late-replacement checks. |
| EC05 invalid explicit role | high / patch (with BH06) | `AdminClaimsTransformation` preserves an invalid explicit role and stops; Operations currently falls back to permission/tenant grants. Align receiver evaluation with the existing facade. |
| VG01 authenticated global count | medium / patch | Pre-verified gap: count is Admin-only, but existing tests authenticate only retry/list or omit the bearer on count. Add ReadOnly/Operator refusal and Admin count readback with the actual channel token. |
| P01 direct cleanup | low / patch | Parent diff inspection found a misindented Admin authorization attribute and duplicate Sample catalog startup-filter registration. Direct indentation/deletion corrections preserve behavior. |
| P02 new-member documentation | low / patch | Newly added public test methods and internal credential-fixture members lack XML comments required by the Hexalith baseline. Add concise documentation without changing assertions. |
| P03 live backend ownership | high / patch | Parent inspection found `DaprTestContainerFixture` defaults to shared Redis/placement/scheduler. The implementer confirmed the earlier live runs supplied no isolated backend overrides; the owned-backend description was false. Replace this test's shared collection with the existing owned Redis/sidecar composition, preserve all actual HTTP/state controls, and disclose prior warm-up/cutover effects without guessing previous state. |
| P04 request-parse exception scope | medium / patch | The first bounded-body correction awaits the downstream pipeline inside its `JsonException` catch. An actor/response JSON failure after an authorized effect would become a client 400. Catch only request parsing failures, preserve stream lifetime/restoration, and verify downstream JSON failures are not reclassified. |

Survivors group into inline policy composition (BH01/EC01), framework aliases (BH02/EC03), human-policy integrity (BH03), privileged backlog compatibility/isolation (BH04/BH05), explicit-role parity (BH06/EC05), bounded action parsing (BH07), migration/issuer documentation (BH09/BH10), topic/probe precedence (EC02), canonical method metadata (EC04), count verification (VG01), and direct cleanup/documentation (P01/P02). There is no frozen-intent change or new public API; these route to one implementation patch handoff.

## Verification

Build projects individually: `dotnet build <project> -c Debug -p:UseHexalithProjectReferences=true -m:1`. Run built xUnit assemblies with `-class`, then affected suites/live controls. Record commands/counts, SHA and CI link/blocker. Run `git diff --check` and `bash scripts/check-committed-files.sh`. Start/inspect Aspire before code edits. Planning has run no tests/runtime.

### Local implementation evidence (2026-10-29)

Planning baseline: `5945ba8b3575f76597075e460bb9a973453272ea`. The verified workspace subsequently includes externally authored commits through `8348bc491ace70dbd0d84c2320a6e4372479bbb9` plus the task-owned working changes; the implementing agent performed no staging, commit, push, reset, or rebase. Task ownership is captured in `/tmp/story514-owned-files.txt` (89 paths). Raw logs remain uncommitted in `/tmp`.

Before edits, `aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` and `aspire describe --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` succeeded with the application resources healthy. `aspire stop --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` completed before compilation.

For each project below, the build command is `dotnet build tests/<project>/<project>.csproj -c Debug -p:UseHexalithProjectReferences=true -m:1`. Each final listed build succeeded. The test command is `dotnet tests/<project>/bin/Debug/net10.0/<project>.dll` with the listed arguments. Full output and exact expanded commands are indexed in `/tmp/story514-verification-manifest.json`.

| Project | Test arguments | Result | Final test log |
| --- | --- | --- | --- |
| `Hexalith.EventStore.ServiceDefaults.Tests` | none | 59 passed | `/tmp/story514-servicedefaults-final.log` |
| `Hexalith.EventStore.Operations.Tests` | none | 98 passed | `/tmp/story514-operations-final.log` |
| `Hexalith.EventStore.Admin.Server.Host.Tests` | none | 70 passed | `/tmp/story514-admin-final.log` |
| `Hexalith.EventStore.Admin.Server.Tests` | none | 775 passed, 13 existing skips | `/tmp/story514-admin-library-r2.log` |
| `Hexalith.EventStore.Sample.Tests` | none | 212 passed | `/tmp/story514-sample-final.log` |
| `Hexalith.EventStore.RestApi.Generators.Tests` | none | 136 passed | `/tmp/story514-generator-all.log` |
| `Hexalith.EventStore.Server.Tests` | `-class '*Authentication*' -class '*OpenApi*' -class '*HttpHostSecurityTests' -class '*SignalRHub*'` | 321 passed | `/tmp/story514-server-final-r5.log` |
| `Hexalith.EventStore.DomainService.Tests` | `-class '*HttpHostSecurityTests' -class '*DomainServiceTrustBoundaryTests' -class '*EventStoreDomainServiceExtensionsTests' -class '*EventStoreDomainEventsEndpointExtensionsTests'` | 196 passed before the additional late-replacement control | `/tmp/story514-sdk-focused-r2.log` |
| `Hexalith.EventStore.DomainService.Tests` | `-method '*LateCanonicalReplacementWithoutCatalogGuardIsDeniedBeforeHandler'` | 1 passed | `/tmp/story514-sdk-late-catalog-r7.log` |
| `Hexalith.EventStore.DomainService.Tests` | `-method- '*HighEntropyPartitionsPromoteAndPruneWithoutTenantCandidateGrowth' -longRunning 30` | 1,281 passed, 1 existing skip; one exact capacity method excluded | `/tmp/story514-sdk-final-r8.log` |
| `Hexalith.EventStore.Server.LiveSidecar.Tests` | `-class '*HttpHostSecurityLiveTests'` | 1 passed on reused shared backends; not owned-infrastructure evidence | `/tmp/story514-live-final.log` |

The unqualified SDK run `timeout -k 10s 180s dotnet tests/Hexalith.EventStore.DomainService.Tests/bin/Debug/net10.0/Hexalith.EventStore.DomainService.Tests.dll -longRunning 30` exited **124** without completing (`/tmp/story514-sdk-full-r3.log`). xUnit identified `DomainPartitionedSharedProjectionRebuildTests.HighEntropyPartitionsPromoteAndPruneWithoutTenantCandidateGrowth`, which processes 10,000 random owner histories in memory, as the long-running case. This test, its provider/handler fixture, the shared projection rebuild/coordinator implementations, and in-memory store have no diff from the planning baseline, and the fixture does not register HTTP/authentication. This is an unchanged projection-capacity validation limit, not evidence of an authentication or environment failure. The one exact method was excluded only through the runner argument for the remaining complete suite; no source skip or weakened assertion was added, and there is **no unqualified full-SDK-suite pass**.

The live control rejects missing/wrong/duplicate channel credentials on subscription/configuration/actor-health/delivery/actor-method routes before activation or persistence, compares raw Redis bytes unchanged, and proves valid-channel delivery and actor controls persist changed markers. It does not qualify actor-peer invocation.

`git diff --check` and `bash scripts/check-committed-files.sh` passed (9,492 tracked files checked; `/tmp/story514-diff-check-handoff.log`, `/tmp/story514-committed-files-handoff.log`). CI was not run for this working tree; no CI link is available, and no CI or production-readiness claim is made.

### Parent implementation and matrix audit (2026-10-29)

The parent inspected the task-owned unified diff against the immutable baseline, including added files (`/tmp/story514-owned-bypmfdx3.diff`, 3,541 lines). The complete workspace snapshot is `/tmp/story514-baseline-p8bp9q7e.diff`; concurrent payload-protection and other planning changes are outside this milestone. All eight implementation tasks have corresponding changes and executed verification. Final test-log summaries were checked directly against the command manifest; all listed lanes have zero errors/failures, with the recorded skips and exact capacity-method exclusion preserved.

| Frozen matrix row | Executed coverage | Evidence |
| --- | --- | --- |
| Unclassified route | `LateUnclassifiedEndpointDeniesEveryCredentialBeforeHandler`; `StartupRejectsMissingOrIneffectiveClassification` | Shared suite: 59 passed; all four caller classes denied and handler count zero |
| Framework delivery | `FrameworkDeliveryRequiresActualChannelTokenInDevelopment`; `FrameworkDeliveryRejectsDuplicateAndMixedCredentialsBeforeHandler`; `RejectedFrameworkRequestsPreserveDurableStateAndNeverActivateActors` | Shared suite and live suite: 59 and 1 passed; raw Redis readback unchanged on rejection, valid delivery/actor markers persisted |
| Operations relay | `RejectedCredentialsProduceZeroActorEffects`; `RejectedTenantProducesZeroActorEffects`; `ValidHumanRelayPreservesTenantAndUsesValidatedAttribution`; `DuplicateActionScopeRejectsBeforeActorWork` | Operations suite: 98 passed; actor calls absent on rejection and receiver-derived attribution on positive actions |
| Probes | `AnonymousInventoryAcceptsOnlyExactProbes`; `ProbeRequestPathMustMatchExactly`; host inventory controls | Shared and scoped host suites passed; similar prefixes, casing and trailing slash confer no exemption |
| New endpoint | `StartupRejectsMissingOrIneffectiveClassification`; `UnclassifiedEndpointsFailStartupInEitherMappingOrder`; `MissingRuntimeInventoryEnrollmentFailsStartup`; `LateCanonicalReplacementWithoutCatalogGuardIsDeniedBeforeHandler` | Shared 59 passed; SDK final 1,281 passed/1 existing skip with only the recorded capacity method excluded; late replacement control separately passed |

This audit accepts the approved HTTP-boundary milestone for independent review only. It does not close the parent story, actor-peer protocol, resumable audit, external/UI conformance, CI or production gates.

### Live evidence ownership correction (review)

The earlier `/tmp/story514-live-http-tests.log` and `/tmp/story514-live-final.log` runs did **not** establish owned Redis, placement, or scheduler infrastructure. The implementing agent supplied no backend launch/cleanup commands or explicit infrastructure environment variables. Inherited infrastructure selection and backend/container identities were not captured; the fixture defaults to shared Redis and installed placement/scheduler. The old final log records only the application listener `http://localhost:41111`, which does not establish backend ownership.

`DaprTestContainerFixture.InitializeAsync` also activated the projection-delivery writer cutover through `IProjectionDeliveryCutover.ActivateAsync` (including its fixture backup/quiescence assertions) and performed an ETag actor warm-up through `RegenerateAsync`/`GetCurrentETagAsync`. Those effects occurred outside the HTTP security test's two seeded marker keys. Their prior persisted state was not captured. No shared values have been guessed, restored, or swept. Earlier references to “owned Dapr/Redis” for these runs were incorrect and are withdrawn.

The review fix removes the shared collection. The replacement uses `RouteCatalogDevelopmentRedis` with its exact container-ID/owner-label checks, a checksum-verified `RouteCatalogDevelopmentSidecar`, a private component directory, and explicit empty placement/scheduler addresses. It imports no application/API tokens and invokes no shared cutover or warm-up fixture. Selected nonsecret identities and identity-checked cleanup observations are emitted by the focused test with `-showLiveOutput`. This remains a direct application-port HTTP boundary test, not actor-peer protocol qualification.

### Review corrections and independent parent verification (2026-10-29)

All accepted Review 1 findings were corrected with internal implementation changes, tests and consumer documentation; no new public runtime API was added. The parent inspected the patched policy combination, human requirement, canonical method handling, Operations scope/body handling, test controls and isolated fixture. No new finding was deferred. BH08 remains the recorded low-severity rejection. The existing independently Admin-authorized global backlog read is preserved; the unidentified bucket requires Admin. This compatibility behavior does not close Story 2.14's corrected platform-scope gate.

The parent independently rebuilt and ran all nine affected lanes using the commands in `/tmp/story514-parent-verification.json` and `/tmp/story514-parent-verify.py`. Source baseline and workspace HEAD remain `5945ba8b3575f76597075e460bb9a973453272ea` and `8348bc491ace70dbd0d84c2320a6e4372479bbb9`, respectively, with the reviewed working changes. All nine builds succeeded. Final results supersede earlier implementation counts:

| Project/lane | Passed | Existing skips | Parent log |
| --- | ---: | ---: | --- |
| ServiceDefaults, full | 69 | 0 | `/tmp/story514-parent-servicedefaults-test.log` |
| Operations, full | 117 | 0 | `/tmp/story514-parent-operations-test.log` |
| Admin host, full | 70 | 0 | `/tmp/story514-parent-admin-server-host-test.log` |
| Admin library, full | 775 | 13 | `/tmp/story514-parent-admin-server-test.log` |
| Sample, full | 212 | 0 | `/tmp/story514-parent-sample-test.log` |
| REST generator, full | 136 | 0 | `/tmp/story514-parent-restapi-generators-test.log` |
| Gateway authentication/OpenAPI/host/SignalR | 321 | 0 | `/tmp/story514-parent-server-test.log` |
| SDK, excluding only the recorded capacity method | 1,285 | 1 | `/tmp/story514-parent-domainservice-test.log` |
| Isolated live HTTP/state proof | 1 | 0 | `/tmp/story514-parent-server-livesidecar-test.log` |
| **Total** | **2,986** | **14** | **Zero errors or failures** |

The exact capacity-method exclusion and earlier 180-second exit 124 remain disclosed above; this is not an unqualified full-SDK-suite pass. Every frozen matrix row and the accepted review regressions ran in these passing lanes. The final live test creates a private, random-port Redis container and checksum-verified sidecar, records their exact identities, disables placement/scheduler, and removes only its own resources after identity checks. Its negative requests leave raw persisted bytes unchanged and activate no actors; matching controls persist their expected markers. It does not use the shared cutover/warm-up fixture.

`git diff --check` and `bash scripts/check-committed-files.sh` passed again (9,492 tracked files). CI remains unrun, with no CI link or production qualification claimed. This spec is **done for the approved bounded milestone**; parent Story 5.14 remains open for actor-peer/execution-context qualification, resumable audit and external/UI conformance.

The workflow's local commit is prepared in an isolated checkout on `fix/story-5-14-http-host-protection`, preserving the shared main checkout and unrelated edits. Exact candidate validation with the repository-pinned commitlint **21.1.0** succeeded: `node node_modules/@commitlint/cli/cli.js --edit /tmp/story514-commit-message.txt --verbose` reported zero problems and zero warnings (`/tmp/story514-commitlint-preflight.log`). No push or pull-request mutation is part of this run.

### Resumed Review 2 verification (2026-12-06)

All 12 open Review 2 patches are applied across 13 test files. The quick review added four signed non-admin denial cases to the Operations count-route theory. No product code, dependency or submodule changed. This is the approved HTTP-host milestone follow-up, not a new parent-story or production qualification. Local evidence uses baseline `53fd020f1ce1820fe2a1812911c2f3cc3bfd9b25` plus the uncommitted changes. CI was not run and no CI link exists for this working tree.

Each project built using `dotnet build "tests/$project/$project.csproj" -c Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" --disable-build-servers -m:1` in a `run-with-temp bash` job with `MSBUILDDISABLENODEREUSE=1`. Tests used `dotnet "$TMPDIR/artifacts/bin/$project/debug/$project.dll"` with the filters below.

| Project suffix (prefix `Hexalith.EventStore.`) | Runner arguments | Result |
| --- | --- | --- |
| `Operations.Tests` | none | 152 passed |
| `ServiceDefaults.Tests` | none | 160 passed |
| `Server.Tests` | `-class '*HttpHostSecurityTests' -class '*WorkloadBindingAuthorityTests'` | 105 passed |
| `DomainService.Tests` | `-class '*DomainServiceTrustBoundaryTests' -class '*EventStoreReminderCompositionTests' -class '*EventStoreDomainServiceExtensionsTests'` | 254 passed |
| `RestApi.Generators.Tests` | none | 322 passed |
| `Server.LiveSidecar.Tests` | `-class '*HttpHostSecurityLiveTests' -showLiveOutput` | 1 passed |
| `IntegrationTests` | not run | Build passed. The two Tier-3 helpers were compile-checked only because their fixture runs a writer cutover against shared Redis. |

**Final independent rerun:** 994 passed, zero failures or skips. `python3 tools/prepare-route-catalog-tools.py` staged the checksum-pinned sidecar. The live test used `EVENTSTORE_ROUTE_CATALOG_DAPRD="$TMPDIR/route-catalog-tools/daprd"`, confirmed that bindable denied requests left Redis state unchanged, verified positive writes, and cleaned up its own Redis, sidecar and scratch directory. `git diff --check` and `bash scripts/check-committed-files.sh` passed (10,072 tracked files). Final rerun logs are under `docs/evidence/story514-review2-verify/parent/` and are not tracked.

| Frozen matrix row | Executed coverage on this resume |
| --- | --- |
| Unclassified route | `LateUnclassifiedEndpointDeniesEveryCredentialBeforeHandler` and `StartupRejectsMissingOrIneffectiveClassification` in ServiceDefaults. |
| Framework delivery | `FrameworkDeliveryRequiresActualChannelTokenInDevelopment` and `FrameworkDeliveryRejectsDuplicateAndMixedCredentialsBeforeHandler` in ServiceDefaults, plus the isolated persisted-state test in LiveSidecar. |
| Operations relay | Credential and tenant rejection tests, Admin reserved-tenant denial, and `ValidHumanRelayPreservesTenantAndUsesValidatedAttribution` in Operations. |
| Probes | `AnonymousInventoryAcceptsOnlyExactProbes` and `ProbeRequestPathMustMatchExactly` in ServiceDefaults. |
| New endpoint | `StartupRejectsMissingOrIneffectiveClassification` and `MissingRuntimeInventoryEnrollmentFailsStartup` in ServiceDefaults, plus `LateCanonicalReplacementWithoutCatalogGuardIsDeniedBeforeHandler` in the SDK. |

The pre-edit isolated Aspire AppHost started. `run-with-temp timeout -k 5s 45s aspire wait eventstore --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` exited 124 while the gateway waited and Keycloak was still starting. The AppHost was stopped. This is not a healthy full-topology baseline. Executable Gateway and Operations durable-state evidence for D-1, actor execution context/peer qualification, resumable audit, external/UI conformance, and maintainer PR approval remain open.

### Review Findings

Code review 2026-10-29, chunk A of 4 (`src/Hexalith.EventStore.ServiceDefaults`, baseline `5945ba8b3`..`7e136f7e0`). Chunks B (Gateway/SDK/REST generator/Sample), C (Operations/Admin) and D (tests/docs) are not yet reviewed.

- [x] [Review][Patch] Development readiness reports configured while the channel now rejects tokenless deliveries — `DaprAppChannelTokenValidator.IsConfigured` still returns true under `IsDevelopment()`, so `DaprAppChannelTokenHealthCheck` reports Healthy with no `APP_API_TOKEN` while every channel-protected delivery gets 401. Drop the Development exemption from `IsConfigured`, update the `IsValid`/`IsConfigured` docs, and add a Development/no-token readiness case beside `AppChannelReadiness_ProductionRequiresConfiguredSecret`. [src/Hexalith.EventStore/Authentication/DaprAppChannelTokenValidator.cs:27]
- [x] [Review][Patch] Stale Development-exemption surface — `DaprAppChannelTokenStatus.NotRequired` and `DevelopmentUnverifiedChannel` are never produced or admitted, yet docs/tests still describe them as reachable (`DaprInternalAuthenticationHandlerTests.cs:~525` asserts `IsAdmitted == (expected == NotRequired)`; `EventStoreRateLimitPartitionTests.cs:48` builds a channel from the unreachable value; rate-limit partition comment). Correct the comments/tests; keep the public enum member. [src/Hexalith.EventStore.ServiceDefaults/Authentication/DaprAppChannelToken.cs:49]
- [x] [Review][Defer] Channel handler fails any request carrying `Authorization` (unverified, would be medium) [src/Hexalith.EventStore.ServiceDefaults/Authentication/DaprSidecarChannelAuthenticationHandler.cs:38] — deferred: no `RequireEventStoreChannel` route in this chunk is shown to receive a caller bearer. Settle in chunks B/C by confirming `ProjectionNotificationController` (service-invocation) and the Operations relay never present the channel scheme alongside a bearer.

#### Rejected

- `false` — Per-request `ValidateAsync` skips fallback/human-policy checks for late endpoints: it re-checks both on every call (`EventStoreHttpEndpointInventory.cs:28-37`).
- `false` — Options validator `services.Any` is registration-order dependent: it runs at `ValidateOnStart` over the final collection, and `MapWorkloadAuthority` plus the startup validator each guard independently.
- `false` — Middleware 404 before `UseRouting`: `Program.cs:38` runs `UseRouting` before `UseEventStoreHumanSurface` (:45) and `UseEventStoreHttpHostSecurity` (:52); an ordering mistake fails loudly closed.
- `false` — Swagger guard bypass via casing/encoded/dot segments: `PathString.StartsWithSegments` is case-insensitive and the path is decoded and normalised before it.
- `false` — Human requirement fails open when `Resource` is not `HttpContext`: ASP.NET Core 10 endpoint authorization always supplies `HttpContext`, and `IsHuman` still gates the principal.
- `false` — No tests for the new behaviour: they are in chunk D (`HttpHostSecurityTests*.cs`), outside this diff.
- `low` — `/Health` and `/health/` return 403 instead of probing: fails closed per the spec's exact-match rule; probes use the literal paths.
- `low` — `GetValue<bool>` throws `FormatException` on non-boolean `Enabled`: fails loudly at startup, which is acceptable.
- `low` — Per-request inventory allocations and string-based `Dapr.ITopicMetadata` check: no demonstrated impact; a cache would add complexity.
- `low` — Fixed framework-route list may miss other `/dapr/*` routes: unreachable here; topic metadata covers subscribed handlers.
- `low` — Embedded-authority token route 400s behind a TLS-terminating proxy: affects only explicitly nonconforming Development fixtures and fails loudly.
- `low` — Missing `WWW-Authenticate` on the Swagger 401, duplicated header-count checks, null-`effective` message wording: cosmetic.

Code review 2026-10-29, chunk B+C of 4 (all `src/` production code, baseline `5945ba8b3`..working tree; chunk D tests/docs still unreviewed). Layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor.

- [x] [Review][Decision] RESOLVED (a, keep human-only; production problem type URIs resolve at hexalith.io, so the gateway `/problems` copy is dev/docs only): `/problems` error-reference pages now require the human policy — problem-details `type` URLs point at `/problems/*`, so clients following the link get 401. Options: (1) keep human-only and accept it, (2) keep `/problems` publicly readable as an explicit documented exception (conflicts with "no anonymous exception"), (3) serve problem pages from a non-API static surface. [src/Hexalith.EventStore/OpenApi/ErrorReferenceEndpoints.cs:~149]
- [x] [Review][Patch] Tier-3 live tests still expect anonymous 200 on `/openapi/v1.json`, swagger and `/problems` routes — they now get 401; authenticate `EventStoreClient` with the token the sibling Tier-3 tests use and add one anonymous-401 control. [tests/Hexalith.EventStore.IntegrationTests/ContractTests/LiveCommandSurfaceSmokeTests.cs:44, OpenApiE2ETests.cs:32-95]
- [x] [Review][Patch] Operations `DaprAppChannelTokenMiddleware` and `DaprAppChannelSecurity.RequiresToken` are unreferenced by `Program.cs`; delete them and `DaprAppChannelTokenMiddlewareTests.cs` (live protection is in `EventStoreOperationsHostTests`/`HttpHostSecurityTests`). [src/Hexalith.EventStore.Operations/Security/DaprAppChannelTokenMiddleware.cs]
- [x] [Review][Patch] `AdminTenantsController` carries `[Authorize(Policy = "EventStoreHuman")]` on one action only; move it to class level so the library matches the Admin host's composed policies. [src/Hexalith.EventStore.Admin.Server/Controllers/AdminTenantsController.cs:31]
- [x] [Review][Defer] `ReminderCallbackTokenFilter` still admits tokenless Development callbacks (`IsConfigured => IsDevelopment() || ...`, line 35/90) — deferred: not touched by this diff; actor routes separately require the channel policy. Would be medium if a reminder callback route lacks that policy; settle by confirming the reminder route's endpoint metadata.

#### Rejected (chunk B+C)

- `false` — `IsConfigured` leaves an unused `environment` parameter (CS9113): `IsValid` still passes `environment` to `Verify`.
- `false` — Dead-letter `unidentified` tenant fails `IsCanonicalTenant`: the value matches `[a-z0-9-]`.
- `false` — Operations omitting `dapr-caller-app-id` bypasses Admin binding: frozen spec says the header "can only deny mismatches"; role/tenant come from the validated credential.
- `false` — Operations Development start without a token is unsafe: every relay call is rejected at request time, fail-closed.
- `false` — Swagger/browser access impossible without a header: header-only human surface is the frozen intent.
- `false` — Admin `PostConfigure` null policy: `AddAdminApi` registers the three policies; absence fails loudly at startup.
- `low` — Per-request `ValidateAsync` cost, silent 403/404 on late endpoints, literal `"EventStoreHuman"`/`"Bearer"` strings, duplicated role mapping, relay body buffering/overflow arithmetic, `/HEALTH` casing 403, exception-driven `Finally` fallback, unused `NotRequired`/`isDevelopment` shims (already scoped by the chunk A patch), snapshot-protector layout change in an unrelated commit, formatting/using order: no demonstrated user harm, or fix adds complexity.
- `low` — `RequirePublicEndpoint` removed without `[Obsolete]`/diagnostic: the generic startup message fails loudly and the spec intends no anonymous exceptions.
- `low` — Generated `[Authorize(Policy="EventStoreHuman")]` needs host registration: sample/catalog hosts register it; a missing policy fails loudly.

#### Review pass 2 (2026-10-30, `src/` chunk 1 of 3, `5945ba8b3..d98b014a3`)

- [x] [Review][Decision] RESOLVED (1a, accept and amend notes; hunks stay as landed in `79f6cf2f5`, which is on `origin/main`): Payload-protection/governance public API and behavior changes ride in the 5.14 range — adds `IAnchoredStateTransitionAuthority.ReadAdmittedOriginalAsync`, `IGovernanceScopeGuard.LookupOriginalAsync`, `InteractionOccurrenceSealedResult.SnapshotReplaySkeleton`, `IInteractionProtectionBindingProvider.IsCustodyPermanentlyLostAsync`/`ReadErasedSnapshotSkeletonAsync`, `DeletionConsumptionIdentity.RevocationBlockReceiptId`, plus `RecoverableAnchoredState`, `InteractionPayloadProtectionService`, `GovernanceScopeGuardOwner` behavior. Contradicts "no new public runtime API" (Implementation Notes) and the out-of-scope actor/audit boundary. Options: (1) accept and amend the notes, (2) move these hunks to their owning story/commit. [src/Hexalith.EventStore.Contracts/Security/, src/Hexalith.EventStore.PayloadProtection/, src/Hexalith.EventStore.Server/Security/]
- [x] [Review][Decision] RESOLVED (2a, carried-only until the deferred actor-protocol/resumable-audit work; the HTTP boundary derives `sub` from the validated bearer and never from the body): `DeadLetterActionRequest.RequestedBy` is set from the validated `sub` but nothing downstream reads it (`DeadLetterDrainActor` does not use it) — Task 6 promises validated downstream attribution. Options: (1) accept as carried-only until the deferred actor-protocol story and say so in the spec, (2) consume it in the drain actor/audit now. [src/Hexalith.EventStore.Operations/Endpoints/DeadLetterOperationsEndpointExtensions.cs:229]
- [x] [Review][Patch] FIXED (`RecoverableAnchoredStateTests.AbsentPendingCarrierRecoversOnlyIndependentlyAdmittedOriginal`, `PublishedTrustOwnerStateAuthorityTests.AdmittedOriginalReadForwardsOnlyToExactSingleEnrolledOwner`; mutation-checked: deleting the branch fails 2 of 3 cases; the internal one-line `DeadlineDeletionConsumptionAuthority` forwarder is not separately tested) No test exercises the new `pending is null && recoverAdmittedOriginal` branch or the two `ReadAdmittedOriginalAsync` forwarders; deleting the branch keeps every test green. Add a `pending: null` case (original found / null) and a forwarding test for the published-trust owner selection. [src/Hexalith.EventStore.Contracts/Security/RecoverableAnchoredState.cs:31]
- [x] [Review][Patch] FIXED (`GovernanceScopeGuardTests.LookupOriginalReturnsOnlyExactCommittedReceiptUnderUnchangedCurrentProof`: valid/stale/changed/intent/uncommitted/no-authority) `GovernanceScopeGuardOwner.LookupOriginalAsync` has no test: add accept case plus stale proof, proof-hash mismatch, intent-digest mismatch, non-Committed status and null-authority rejections. [src/Hexalith.EventStore.Server/Security/GovernanceScopeGuardOwner.cs:13]
- [x] [Review][Patch] FIXED `ReplaceAttestation` test never asserts `ReferenceId == batch.BatchId` after the reducer change. [src/Hexalith.EventStore.Server/Security/GovernanceScopeGuardReducer.cs:228]
- [x] [Review][Defer] `IsCustodyPermanentlyLostAsync` is a remote call inside the per-entry snapshot loop and on the event read path; a bindings outage could make readable data `Unreadable` — deferred: unverified (would be medium); settle by checking provider caching and whether the call precedes the normal unprotect. [src/Hexalith.EventStore.PayloadProtection/InteractionSnapshotEntriesProtector.cs:75]
- [x] [Review][Defer] Retry of a seal retained before the skeleton field existed may compare unequal (null vs derived skeleton) and report a conflict — deferred: unverified (would be medium); settle by reading `InteractionOccurrenceProtector.Equal` against a legacy retained record. [src/Hexalith.EventStore.PayloadProtection/InteractionOccurrenceProtector.cs]
- [x] [Review][Defer] `UseEventStoreDomainServiceEndpointSecurity` uses `GetRequiredService<EventStoreHttpEndpointSource>` while capture tolerates absence — deferred: unverified (would be medium); settle by confirming every `MapEventStoreDomainService` caller registers the security services. [src/Hexalith.EventStore.DomainService/EventStoreDomainServiceSecurityExtensions.cs]

##### Rejected (pass 2)
- `false` — `QueriesController` loses class-level `[Authorize]`: both actions (`owner-authority/workload`, `POST`) carry explicit policies.
- `false` — `ReadBoundedBodyAsync` undefined: exists as `internal static` at `DeadLetterOperationsEndpointExtensions.cs:249`.
- `false` — `checked()` overflow on body limit: `MaxActionItems` is validated to 1..1000.
- `false` — `ProtectedSnapshotPayloadV2` record compares `byte[]`: members are strings.
- `false` — EventStore `Program.cs` aborts when the workload authority is enabled: intended by the Issuer decision (reject on conforming hosts, loud failure).
- `false` — `DaprAppChannelTokenValidator.IsConfigured` claim and `/problems` human policy: already settled in Review Findings chunk A and the resolved `/problems` decision.
- `low` — Probe casing/trailing slash, per-request `ValidateAsync`, magic strings, `Finally` fallback, unused `isDevelopment`, using order, tenant length constant, HTTP-in-Development bootstrap, `LookupOriginalAsync` catch-all (matches three sibling methods), missing cancellation token in `RecoverableAnchoredState` (needs a new parameter): already rejected in earlier passes or no demonstrated harm.

#### Review pass 2 (2026-10-30, `tests/` chunk T1, `5945ba8b3..d98b014a3`)

Scope: the 5.14-owned HTTP-host tests and fixtures (43 files). Owner decision (2026-10-30): the ext-protection test riders (`PayloadProtection.Tests`, `Server.Tests/Security`, LiveSidecar `ProjectionBoundedIdentity*`) and `tools/ext_protection_1*` are not reviewed under 5.14; this chunk closes the 5.14 review. Layers: Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor.

- [x] [Review][Patch] Operations `DaprAppChannelSecurity.ValidateConfiguration` lost its only test with the deleted `DaprAppChannelTokenMiddlewareTests.cs`, yet `Program.cs:15` still calls it; removing its Production throw fails no test. Restore Production/Staging null/blank-token refusal. [tests/Hexalith.EventStore.Operations.Tests/EventStoreOperationsHostTests.cs; src/Hexalith.EventStore.Operations/Security/DaprAppChannelSecurity.cs:12]
- [x] [Review][Patch] The 403 branch of `UseEventStoreHumanSurface` (authenticated workload or mixed credential on Swagger) is untested on every host; reducing it to `!result.Succeeded` fails no test. Add workload and mixed rows on gateway documentation routes expecting 403. [tests/Hexalith.EventStore.Server.Tests/HttpHostSecurityTests.cs:37]
- [x] [Review][Patch] Reserved `system` tenant is never rejected for an Admin: Admins skip the grant check, so `tenant != "system"` in `IsCanonicalTenant` is their only guard and deleting it fails no test. Add Admin list/action rows with `tenantId=system` expecting 403 and zero actor calls. [tests/Hexalith.EventStore.Operations.Tests/HttpHostSecurityTests.Review.cs:72; src/Hexalith.EventStore.Operations/Security/OperationsHttpSecurityExtensions.cs:124]
- [x] [Review][Patch] Operations `ResolveRole` identity-provider claims (`role`, `roles`, `is_global_admin`) are untested; only `eventstore:admin-role` and `global_admin` are exercised, so an Admin identified by IdP roles could regress to 403 unnoticed. Add role-claim rows on the Admin-only count route. [tests/Hexalith.EventStore.Operations.Tests/HttpHostSecurityTests.Review.cs:92; src/Hexalith.EventStore.Operations/Security/OperationsHttpSecurityExtensions.cs:154]
- [x] [Review][Patch] List endpoint never receives an unauthorized (`tenant-b`) or reserved (`system`) tenant; only missing/duplicate/valid rows exist. Add both rows expecting 403. [tests/Hexalith.EventStore.Operations.Tests/HttpHostSecurityTests.cs:121]
- [x] [Review][Patch] Live test's rejected `/story514/delivery` requests carry no `?marker=`, so an admitted request would fail binding and write nothing; the delivery durable-state assertion cannot fail. Send `?marker=denied` on rejected deliveries. [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/HttpHostSecurityLiveTests.cs:119]
- [x] [Review][Patch] `GetAuthorizedAsync` disposes its `HttpRequestMessage` while the resilience-handler client may still be sending it (non-async `using` returning `SendAsync`). Make it `async` and await. [tests/Hexalith.EventStore.IntegrationTests/ContractTests/LiveCommandSurfaceSmokeTests.cs:35; tests/Hexalith.EventStore.IntegrationTests/ContractTests/OpenApiE2ETests.cs:27]
- [x] [Review][Patch] `ValidHumanRelayPreservesTenantAndUsesValidatedAttribution` never asserts which actor method ran; `/skip` wired to `RetryAsync` would pass. Assert the received method name. [tests/Hexalith.EventStore.Operations.Tests/HttpHostSecurityTests.cs:109]
- [x] [Review][Patch] Renamed nonconforming-fixture issuer tests keep dead `Environments.Production` substitutes and "The production issuer" wording, implying Production coverage they no longer have. Delete the dead setup and correct the summary. [tests/Hexalith.EventStore.Server.Tests/Authentication/WorkloadBindingAuthorityTests.cs:60,65,217]
- [x] [Review][Patch] Two DomainService test summaries describe pre-5.14 fallback behavior (`PreMappedActorHandlersAreNotDuplicated`, `EndpointInventory_NeverClassifiesEndpointsUsingFallback`). [tests/Hexalith.EventStore.DomainService.Tests/EventStoreReminderCompositionTests.cs:182; tests/Hexalith.EventStore.DomainService.Tests/EventStoreDomainServiceExtensionsTests.cs:1534]
- [x] [Review][Patch] `calls.ShouldBe(0)` after an expected startup throw cannot fail (no request is sent). Delete it. [tests/Hexalith.EventStore.DomainService.Tests/DomainServiceTrustBoundaryTests.cs:813; tests/Hexalith.EventStore.ServiceDefaults.Tests/HttpHostSecurityTests.Review.cs:87]
- [x] [Review][Patch] Stray `" );` formatting artifact. [tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiControllerGenerationTests.cs:26]
- [x] [Review][Defer] Sample API host never registers `AddEventStoreRouteCatalog`, so `GeneratedRouteCatalogFilter` never installs the validator and every generated action refuses dispatch (503) in the real host and AppHost `sample-api`; the 5.14 Sample tests inject `SampleApiCatalogTestStartupFilter`, hiding it. [samples/Hexalith.EventStore.Sample.Api/Program.cs; tests/Hexalith.EventStore.Sample.Tests/SampleApiCatalogTestStartupFilter.cs] — deferred: pre-existing since 5.13 `00ace9281` (generated-action catalog gate); medium; settle by deciding whether Sample.Api registers the route catalog (5.13 consumer migration), then add one real-host Sample test without the stub.

##### Rejected (pass 2, tests/ T1)
- `false` — `AdminTestHost` fake `EventStoreHuman`/`Bearer` scheme and no `EventStoreHuman` assertion in `AdminActionSecurityMetadataTests`: the Admin host `PostConfigure`s every Admin policy with `Combine(CreateHumanPolicy())` (`Admin.Server.Host/Program.cs:35-40`), `AdminInventoryResolvesEveryNamedPolicyAndScheme` fails if any Bearer endpoint loses the human requirement, and `ComposedHumanPolicyRetainsCredentialKind` proves the composition rejects workload bearers.
- `false` — Operations accepts requests with no `dapr-caller-app-id`: frozen intent ("caller app headers can only deny mismatches"), already settled in chunk B+C.
- `false` — Late-endpoint denials (`LateCanonicalReplacement…`, aliases, inline schemes, topic-on-`/health`) lack positive controls and may pass for the wrong reason: the middleware validates only the matched endpoint, so classified late endpoints are admitted; the Review 1 parent probe executed the unguarded replacement with these same credentials before the EC04 fix.
- `false` — `OpenApiWebApplicationFactory` default human bearer lets anonymous paths pass by accident: documented fixture choice; every anonymous security test clears it and asserts 401.
- `false` — Hand-built `SubmitCommandHandler` in `DaprInternalAuthenticationHandlerTests` breaks idempotency/folders submits: that suite sends neither; the four-argument constructor is the documented test seam.
- `false` — `DisableControlPlane` silently no-ops: the fixture constructor always adds both flags as separate arguments and the only caller runs before `StartAsync`.
- `false` — Live test does not report unqualified actor-peer paths: the test summary and Verification sections state it qualifies no actor-peer invocation.
- `false` — `EventStoreRateLimitPartitionTests` still uses `DevelopmentUnverifiedChannel`: it asserts that legacy value is not trusted, which remains correct for the kept public constant.
- `false` — Operations `ValidateConfiguration` still exempts Development: settled in chunk B+C (request-time channel verification fails closed in every environment).
- `low` — Live anonymous-401 checks only `/openapi/v1.json`: the in-process gateway test covers all documentation paths; Tier-3 contract tests are not CI-gated.
- `low` — Operations credential-matrix overlaps and gaps (`forged-caller` equals `invalid`, duplicate caller header, `sub` count, `Basic`, `ShouldBeOneOf`, no valid row in that shape, workload-only, absent/65-character tenant): caller headers can only deny; the caller-header shape is validated with 200 by `DeadLetterListProjectionTests`; each extra branch adds test complexity for no demonstrated defect.
- `low` — Operations framework-route controls are weak (`ShouldNotBe(Unauthorized)`, vacuous actor POST row, no untokened framework rows): `EveryOperationsEndpointHasResolvedNamedClassification` fails if any framework route loses the channel-only policy and shared suites prove that policy's rejections; a real actor positive control needs activation the test host cannot satisfy.
- `low` — Startup-refusal tests assert only the exception type: each row maps one endpoint whose only defect is the named one, and enrollment/embedded-authority causes are excluded by construction; message fragments need per-row parameters.
- `low` — Duplicated HS256 token builders, type-name requirement match, missing `/healthz` positive control, `isDevelopment` parameter, single-controller generator fixture, live cleanup exception-safety and literal log text, Kestrel comma-joining "duplicate" tokens (the `Duplicate` branch is covered through TestServer), gateway framework negatives only, unconfigured Sample channel value, unprobed reminder/timer routes (inventory treats `/actors/` as framework), untested Map conforming-source clause and `/ready` row, untested issuer `Usable` gate (startup, options and Map refusals all precede issuance and are tested): no demonstrated harm, or the fix adds tests/branches beyond a direct correction.
- `low` (maybe-false) — Tier-3 `LiveCommandSurfaceSmokeTests`/`OpenApiE2ETests` changes were never executed: settle by running both classes under the Aspire fixture; not CI-gated.
- Rejected (spec edit) — Verification wording "compares raw Redis bytes" overstates a `HashGet(data)` string comparison: the fix edits this spec.


## Migrated epic acceptance criteria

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

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR26 in the approved v6 planning sources.
- R5 — FR28 in the approved v6 planning sources.
- R7 — FR34 in the approved v6 planning sources.
- R8 — NFR1 in the approved v6 planning sources.
