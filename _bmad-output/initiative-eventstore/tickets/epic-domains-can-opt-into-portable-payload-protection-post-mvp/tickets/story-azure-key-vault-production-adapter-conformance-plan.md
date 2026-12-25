---
title: 'Story 8.6: Azure Key Vault Production Adapter Conformance'
type: feature
created: '2026-11-03'
status: in-progress
delivery_scope: post-mvp
execution_disposition: deferred-post-mvp
route: dispatch
review_loop_iteration: 0
baseline_commit: 45d29a03d8be155d2251251a5bc6ba42035b672d
story_key: 8-6-azure-key-vault-production-adapter-conformance
approval_date: '2026-11-03'
approved_exception_sha256: fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394
approved_correction_sha256: 360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e
approved_diagnostic_policy_sha256: a0a746aeab4de17c1b1b95cfa37fbf42a119e29af0c7354fe174d09512b389d9
approved_diagnostic_supplement_sha256: 4d84b1e303e41d97cca80d0259f1a28fb461e6b86a10e8c9269a90ae08e85feb
context:
- '{project-root}/_bmad-output/implementation-artifacts/story-8-6-msal-4-94/decision-proposal.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-8-context.md'
- '{project-root}/_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-5-lifecycle-protocol-amendment.md'
- '{project-root}/_bmad-output/implementation-artifacts/story-8-6-dapr-qualification.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-6-crypto-boundary-amendment.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-6-azure-core-pin-correction.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-6-identity-diagnostics-disposition.md'
ticket: 6
v6_key: 8-6-azure-key-vault-production-adapter-conformance
---

## Owner scope disposition — 2026-11-06

The owner clarified during this build run: "Azure is not in MVP scope. On premise 192.168.1.30 K8S is the staging/production platform. Infrastructure is managed by module Hexalith.Platform." This confirms the PRD and Epic 8's existing post-MVP scope. Story 8.6's Azure work is deferred; Azure provisioning, authority/custody documents and live conformance are not MVP prerequisites.

The MVP staging/production target is the owner's on-premises Kubernetes platform at `192.168.1.30`. [Hexalith.Platform](../../../../../references/Hexalith.Platform/README.md) owns infrastructure preparation, composition and deployment. Its [staging foundation](../../../../../references/Hexalith.Platform/eng/staging-foundation/README.md) retains its own prerequisites; identifying the target does not establish deployment readiness. EventStore does not provision a replacement backend or move Platform infrastructure work into this story.

The existing Azure adapter and verification remain retained. `status: in-progress` records incomplete conformance; `execution_disposition: deferred-post-mvp` records the owner's scheduling decision. The approved frozen design and original baseline stay intact. Resume Azure conformance only after explicit post-MVP reactivation and the separately required environment authority. Deferral does not satisfy the live acceptance criteria or authorize Story 8.7, production protection, release or G5.

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The shared engine has no production backend. The pinned Dapr runtime cannot expose the required key operations, and the proposed crypto amendment remains unapproved.

**Approach:** Resolve operation qualification and approve an exact design before adding the non-packable companion adapter. Prove custody, historical reads and failure behavior against an authorized isolated Azure service.

**Owner decision (2026-11-03):** Prepare the scoped Azure SDK exception. This selects the architecture route; exact exception/design approval remains the next checkpoint. Use the attached candidate's remote data-plane design and conservative pending outcome when wrap reconciliation is unknowable.

## Boundaries & Constraints

**Always:** Preserve pdenc-v2/AAD/goldens, exact historical KEK versions, RSA-OAEP-256, ordinary Premium vault and non-exportable provider-generated RSA-HSM-3072. Reuse lifecycle authority, bounded retries, typed outcomes and owned-buffer clearing. Obtain content-bound design/predecessor approval before affected implementation and separate authority before Azure mutations.

**Never:** Infer approval from status; introduce provider dependencies before disposition; use automatic direct-provider fallback, plaintext fallback, production keys/data or a replacement encryption format. Preserve Contracts, Server, Parties, `Interaction*`, frozen authority, release inventory and packability. Provisioning and release are separately authorized.

## I/O & Edge-Case Matrix

| Scenario | Input/state | Required behavior | Failure |
|---|---|---|---|
| Startup | Closed options, identity, current key | Validate profile and fresh 32-byte fixed-time wrap/unwrap probe | Fail readiness on ambiguity; clear probe buffers |
| Wrap/rewrap | Current selection or retained exact target | Bind validated version and owned wrapped bytes | Stale selection blocks new wraps |
| Historical unwrap | Recorded version and wrapped DEK | Use only that exact version; return owned 32-byte DEK | Preserve typed missing/denied/unavailable/consistency outcomes |
| Fault/cancellation | Provider, transport or state uncertainty | Shared total budget, cancellation propagation and clearing | No blind ambiguous replay or inferred absence/deletion |
| Restart/rotation/rollback | Persisted event, snapshot and key history | Read through qualified Dapr state/actor boundaries | Retain historical material and monotonic authority |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.PayloadProtection/PayloadProtectionBackend.cs`, `PayloadBackendResult.cs`, `PayloadBackendFailure.cs`: internal SPI, exact-target wrapping, constructive outcomes and clearing. A companion needs explicit internal visibility; avoid a public Contracts change.
- `PayloadBackendExecutor.cs`, `PayloadKeyResolver.cs`, `KeyReservationCoordinator.cs`, `PayloadKeyRotationCoordinator.cs` in that project: reuse total budgets, leases, retained version and stable reconciliation. Backend lookup failure cannot mean affirmative mutation absence.
- `PayloadProtectionCapabilityProbe.cs`: state-only qualification; does not prove Azure readiness. Preserve its PF-02 checks.
- `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/`: reuse isolated Dapr fixture and logical persisted-state assertions; its fake crypto backend supplies no Azure custody proof.
- `docs/architecture/dapr-infrastructure-exceptions.yaml`: crypto row unresolved. The October crypto draft stays historical/unapproved. The new candidate specifies exact SDK transport, paths, versions and the two proposed Builds catalog additions.

## Tasks & Acceptance

**Execution, in dependency order:**

- [x] `spec-8-6-crypto-boundary-amendment.md` beside this spec — obtain exact-content exception/design approval and record predecessor disposition; preserve original approval bytes. Its named central catalog additions require explicit scope approval before submodule edits.
- [x] `docs/architecture/dapr-infrastructure-exceptions.yaml`, `docs/concepts/dapr-infrastructure-boundary.md` — record only the accepted operation/path disposition and review trigger; keep unresolved guarantees explicit.
- [x] `src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/` — add non-packable project, backend, closed options, validation and readiness types under the approved design; give the companion narrowly scoped internal access in the core project.
- [x] `tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/` — cover the matrix, version/profile mismatches, typed failures, combined budgets, cancellation, zeroing and leak sentinels.
- [x] `tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/`, `.github/workflows/payload-protection-azure.yml` — add explicitly invoked authorized-service qualification, persisted history/fault/rotation/rollback checks, cleanup and retained-key reporting. Register projects in `Hexalith.EventStore.slnx` and lane guards in `ReleasePackageManifestTests.cs` without changing the release set.

Checked tasks record local source delivery and offline verification. Real Azure conformance and the acceptance criteria below remain pending; Story 8.6 stays `in-progress`.

**Acceptance Criteria:**

- Given required design and predecessor decisions, when preflight compares exact identities, then missing or changed authority blocks affected implementation.
- Given the authorized real Premium/HSM/private-network environment, when the complete conformance suite runs, then custody, persisted history, faults, compatibility, buffer ownership and rollback pass with exact versions and limitations recorded; mocks cannot close this gate.
- Given completion review, when source, commands, counts, CI and named owner decisions are assessed, then only explicit 8.7 authorization may follow; production traffic, release and G5 remain separately gated.

## Implementation Notes

- On 2026-12-25 the Administrator [approved](../../../../implementation-artifacts/story-8-6-msal-4-94/owner-approval.json) the [MSAL 4.94.0.0 correlation supplement](../../../../implementation-artifacts/story-8-6-msal-4-94/decision-proposal.md) with SHA-256 `4d84b1e303e41d97cca80d0259f1a28fb461e6b86a10e8c9269a90ae08e85feb` for local implementation and offline validation only. Only the verified event 24 request correlation is excluded from identity comparison. Both diagnostic digests remain required. Package approval and live conformance remain open.

- 2026-11-03: The interactive project owner, Administrator, answered “approve and stop” to the checkpoint covering this specification, the exact scoped Azure SDK exception and its two named Hexalith.Builds catalog additions. Approved exception normative SHA-256: `fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394`. Approved frozen-block SHA-256, including tag lines: `7fe1ee3af25c7199c16a510fc9e5cac210581fe94ef5030a364c04525c86cbff`. Both byte ranges are locked. This is a single-maintainer-attested owner decision, not independent review.
- Predecessor disposition: accept the candidate's exact bound 8.4/8.5 evidence for additive companion development, subject to its required affected regression checks; no CI or Azure conformance is inferred. Approval includes only Azure.Core 1.54.0 and Azure.Security.KeyVault.Keys 4.10.2 catalog additions; Azure.Identity 1.21.0 remains pinned. No catalog change has been applied. On implementation resume, record the accepted exception in the boundary register before introducing dependencies.
- Stop handoff: specification and sprint tracking are `ready-for-dev`; implementation has not begun. Resume this exact spec with bmad-build to enter implementation. Azure resource/identity/network/key/fault mutations, live conformance, production traffic, release, Server enablement and G5 retain their separate gates. Source HEAD at approval was `b18a07c8b19fcdfe38678c94ad34766720f7b979`; the original baseline is preserved and all incorporated approval subjects still match.
- Resume preflight, 2026-11-03: implementation stopped before dependency introduction. The approved Azure.Core 1.54.0 central addition produces NU1109 against the existing Aspire.Hosting.Azure.AppContainers 13.6.4 dependency, which requires Azure.Core >=1.62.0. The unchanged graph resolves 1.64.0: Azure.ResourceManager.KeyVault 1.5.0 requires >=1.63.0 and Azure.Security.KeyVault.Secrets 4.12.0 requires >=1.64.0. Amendment section 4 requires this incompatible graph to return to review. No adapter, accepted-register, catalog, solution, workflow or runtime change was applied. The approved normative range, frozen block, predecessor identities and catalog remain unchanged.
- An isolated alternate catalog using Azure.Core 1.64.0 restores successfully with versionless direct references to Azure.Core, Azure.Identity, Azure.Security.KeyVault.Keys and Aspire.Hosting.Azure.AppContainers. This is compatibility evidence only. Selecting 1.64.0 requires source/API/package/hash review and a new exact-content owner decision covering the revised exception and central catalog edit, while retaining the original approval subject. Neither the successful restore nor this implementation request authorizes replacing the approved 1.54.0 pin. Azure environment authority and live conformance remain separately outstanding.

- Dependency correction approved on 2026-11-03 by Administrator through “approve”: [Azure.Core pin correction](../../../archive-v6/implementation/spec-8-6-azure-core-pin-correction.md), normative SHA-256 `360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e`. This supersedes only the original Core 1.54.0 dependency/package/source identities with Core 1.64.0 and expressly authorizes continuation of additive local implementation and the revised Builds catalog additions. Original approval bytes and predecessor disposition are preserved. The approved context files now jointly govern implementation; no further local dependency approval is required. Azure mutations and live conformance still lack authority.

## Spec Change Log

## Review Triage Log

## Design Notes

Irreversibles: Azure resource/identity/network/key/fault mutations require separate authority. Footprint: companion, two test projects, narrow core access, workflow, solution, boundary documents and two central catalog additions. The SDK pipeline avoids local RSA wrapping; lost wrap responses may stay pending without a new durable journal.

## Verification

Planning preflight: both golden verifiers passed V001–V003; base and lifecycle digests reproduced. The qualification assessment records the isolated API probe. No adapter tests or CI run exist.

After approval, build each affected test project in Debug/source-reference mode; invoke built xUnit v3 assemblies directly. Run the complete existing engine unit/live lanes, invariant V029, package/lane guards and workflow lint. Execute Azure conformance only against its separately authorized environment; record source SHA, commands, pass/fail/skip counts, CI URL and limitations here.

Resume preflight source: `b46fa93e2926c9be39096ae76e920d38d338db8d`; .NET SDK `10.0.403`. All probes below ran locally from the repository root. Scratch inputs, restore logs and selected dependency graphs are retained at `/tmp/story86-catalog-compat-yy973wev/`; these are disposable local observations, not a committed evidence packet or CI artifact.

Each isolated project targets net10.0 with central package management and transitive pinning enabled. `control/` copies the exact approved current catalog and references only the existing Aspire.Hosting.Azure.AppContainers. `candidate/` adds only the two approved catalog rows, retaining the same project. `alternate/` changes only the candidate catalog's Azure.Core pin to 1.64.0 and adds versionless direct Azure.Core, Azure.Identity and Azure.Security.KeyVault.Keys references to exercise the proposed companion dependency graph alongside Aspire. Tracked repository dependency/configuration files were never edited by these probes.

| Exact command | Result | Retained observation |
|---|---|---|
| `python3 /tmp/story86-catalog-compat-yy973wev/verify-authority.py` | PASS; 11 identity checks: base full/normative, lifecycle/effective, approved exception, owning frozen block, both predecessor specs, qualification, catalog and Builds gitlink | `verify-authority.py`, `authority.log`; all asserted identities are recorded in the approved exception |
| `dotnet restore /tmp/story86-catalog-compat-yy973wev/control/CatalogCompatibility.csproj --disable-parallel -p:NuGetAudit=false` | Exit 0; resolves Azure.Core 1.64.0 and Azure.Identity 1.21.0 | `control-restore.log`, `control-selected-graph.json`, `control/obj/project.assets.json` |
| `dotnet restore /tmp/story86-catalog-compat-yy973wev/candidate/CatalogCompatibility.csproj --disable-parallel -p:NuGetAudit=false` | Exit 1; NU1109: Azure.Core downgraded from 1.62.0 to centrally defined 1.54.0; `CatalogCompatibility -> Aspire.Hosting.Azure.AppContainers 13.6.4 -> Azure.Core (>= 1.62.0)` conflicts with `CatalogCompatibility -> Azure.Core (>= 1.54.0)` | `candidate-restore.log`, `candidate-selected-graph.json`, `candidate/obj/project.assets.json` |
| `dotnet restore /tmp/story86-catalog-compat-yy973wev/alternate/CatalogCompatibility.csproj --disable-parallel -p:NuGetAudit=false` | Exit 0; resolves Azure.Core 1.64.0, Azure.Identity 1.21.0 and Azure.Security.KeyVault.Keys 4.10.2 | `alternate-restore.log`, `alternate-selected-graph.json`, `alternate/obj/project.assets.json` |
| `node scripts/payload-protection/verify-golden-vectors.mjs` | Exit 0; PASS V001–V003; Node v26.4.0 / OpenSSL 3.5.7 | `node-goldens.log` |
| `python3 scripts/payload-protection/verify-golden-vectors.py` | Exit 0; PASS V001–V003; Python 3.14.4 / cryptography 46.0.5 / OpenSSL 3.5.5 | `python-goldens.log` |

Preflight totals: two successful restores, one rejected approved candidate, 11 passing identity checks and three passing golden vectors in each independent toolchain. No adapter tests exist or ran; existing engine/live/package/workflow regression lanes remain unrun because affected implementation stopped at dependency preflight. No CI run URL, Azure calls/mutations, custody proof or successor authorization exists for this resume.


## Local implementation handoff — 2026-11-03

Local source work is present for review, but Story 8.6 remains **in-progress**. The approved diagnostic gate found one unresolved failure, and no Azure environment authority or live conformance run exists. The unchecked implementation/test tasks above are not acceptance claims. No 8.7, production traffic, Server enablement, publication, release or G5 authority follows.

Implemented the non-packable companion and two non-packable test projects; exact-version metadata/profile validation; fixed remote RSA-OAEP-256 POSTs using API 2025-07-01; owned bounded request/response buffers; typed outcomes; monotonic current-selection freshness; retained-target wrapping; conservative Ambiguous reconciliation; and a fresh fixed-time readiness probe. Registration is passive and starts no hosted service or Azure request. Story 8.7 must explicitly invoke readiness together with PF-02/lifecycle/fence checks only for an Enabled engine. Contracts, Server, Parties, Interaction code, frozen authority/goldens and the 14-package release inventory are unchanged.

The source-bound register records only the approved scoped SDK exception and correction. Builds has exactly the two approved catalog additions, Core 1.64.0 and Keys 4.10.2; Identity remains 1.21.0. Catalog SHA-256 after those additions is `ccb8ba5c57c744bb9d29060c6e8bf7b930a765d2ee81ab7de42995031f0f6aa7`. The changes remain uncommitted in the owning repositories; no Git history, branches or pointers were mutated.

The standard HttpMessageInvoker and direct DelegatingHandler paths were rejected by loopback observers: the former emitted RequestStart with the URI/path and the latter still emitted ConnectionEstablished with the host. The owned transport instead uses bounded HTTP/1.1 over platform-validated TLS, no redirects/proxy/decompression, strict framing and exact origin/path checks. This is new security-sensitive transport code and has not been exercised against Azure. The named SDK/HTTP observers do not certify raw OS/network EventSources or dump/swap policy.

The pinned SDK also refreshes tokens in background and MSAL can retry token HTTP independently of the ordinary retry options. The credential wrapper preserves actual token expiry, sets RefreshOn to that expiry, and awaits foreground acquisition. An invocation-owned active scope permits one identity request, stops hidden retry work on typed failure, refuses missing/closed scopes and links cancellation. Both metadata and crypto cache paths have short-lived token/cancellation tests; an isolated subprocess using the real pinned managed-identity SDK and a loopback 503 endpoint verifies one physical identity request. Crypto CAE challenge replay is explicitly refused.

### Diagnostic blocker requiring disposition

The retained test `AzureManagedIdentityRetryTests.V081_ManagedIdentityHasOnePhysicalRequestPerAcquisition` fails its strengthened SDK observer assertion. With all applicable public flags disabled (`IsLoggingEnabled`, `IsLoggingContentEnabled`, `IsDistributedTracingEnabled`, `IsTelemetryEnabled`, `IsAccountIdentifierLoggingEnabled`, `IsUnsafeSupportLoggingEnabled`), a fake selected user-assigned client ID is emitted by **Azure-Identity.LogMsalAlways twice** and **Azure-Identity.ManagedIdentityCredentialSelected once**. All three matches are the public client identifier; the identity-header canary is false for every match. This reproduction observed no access token, identity-header secret, vault URI or key URI leak. It used only a loopback identity fixture and made zero Azure calls.

Exact pinned API/decompiled-source inspection finds `Azure.Identity.AzureIdentityEventSource.LogMsalAlways(string)` calls `WriteEvent(24, message)` directly. `ManagedIdentityCredentialSelected(string, string)` checks only EventSource informational enablement and calls `WriteEvent(26, credentialType, id)`. These event methods have no per-client diagnostic-option check. The inspected public credential diagnostic surface supplies no additional suppression beyond the flags already set. The observed raw identifier conflicts with the safe-fingerprints-only diagnostic boundary; it has not been exempted, user-assigned identity support has not been removed, and no reflection/global-event workaround or package substitution was made. At that pre-supplement checkpoint the failing sentinel blocked local completion and the workflow's dependent authorized-service job; the exact later owner disposition is recorded in the approved diagnostic-policy supplement below.

For net10.0, Azure.Identity 1.21.0 is a facade forwarding identity types into Azure.Core 1.64.0; the inspected emitter implementations are therefore in Core's package/source identity `254a1b693af968afee40958e77d0762b44a1b13c`. Identity retains source identity `f7400e4471111bf7f2154834022786119acbdd77`; Keys retains `94d96d1ca05657c51326df85d11ec829a89b85fd`. Existing transitive MSAL is Microsoft.Identity.Client 4.92.0; no additional direct package reference or pin was added.

### Verification commands and observed results

Source base is `b46fa93e2926c9be39096ae76e920d38d338db8d` plus the uncommitted local changes. The owning original baseline remains unchanged. SDK 10.0.403; runtime 10.0.14; runtime source identity `0427b9abbead3fa64c6655eb4290c537397131fa`. Commands ran locally from the repository root. There is **no CI run URL**.

| Exact command | Result |
|---|---|
| `python3 /tmp/story86-catalog-compat-yy973wev/verify-authority.py` followed by correction-marker SHA-256 verification before edits | PASS: 12 original approval/frozen/predecessor/catalog/gitlink/correction identity checks |
| `aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive`; `aspire describe --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive --format Json`; `aspire stop --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` | Exit 0 each; lifecycle baseline inspected and stopped; not a whole-topology readiness proof |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll` | 138 total: **137 passed, 1 failed**, zero skipped; SDK identity-event sentinel above remains failing |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -preEnumerateTheories -list tests` | 12 discovered, **not executed**: 11 healthy/boundary cases plus one prepared-real-fault case |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1`; `dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll` | PASS: 1,021 total, zero failed/skipped |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1`; `dotnet tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.dll` | PASS: 31 total, zero failed/skipped; real isolated Dapr PF-02/lifecycle lane, fake crypto backend |
| `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll -method Hexalith.EventStore.PayloadProtection.Tests.AadPathTests.V029_InertPlatformNormalizer_FailsClosedThroughCoreWriteSeams` | PASS: 1 total, zero failed/skipped |
| `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1`; `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Packaging.ReleasePackageManifestTests` | PASS: 149 package/lane/workflow guards, zero failed/skipped |
| `dotnet build src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS: affected existing Azure consumer graph, zero warnings/errors |
| `node scripts/payload-protection/verify-golden-vectors.mjs`; `python3 scripts/payload-protection/verify-golden-vectors.py` | Each PASS V001–V003; original envelope/wrapper hashes preserved |
| `actionlint .github/workflows/payload-protection-azure.yml`; `git diff --check` | PASS |

Resolved graphs are retained at `/tmp/story86-dependencies/{adapter,unit,live}-graph.json`, produced with `UseHexalithProjectReferences=true dotnet list <owning-project.csproj> package --include-transitive --format json --no-restore`. A local CycloneDX 1.6 package inventory of 65 resolved components is `/tmp/story86-dependencies/companion-test-sbom.cdx.json`; it is implementation dependency evidence, not release provenance. The script and package-hash/API/library observations remain beside it. Approved nupkg SHA-256 values for Core, Identity and Keys were reproduced exactly. Selected assembly/file versions are Core `1.64.0.0` / `1.6400.26.52605`, Identity `1.21.0.0` / `1.2100.26.21009`, Keys `4.10.2.0` / `4.1000.226.50206`. Temporary observations are disposable, not a committed evidence packet or CI artifact.

The manually invoked Azure job requires a protected private ephemeral runner group, exact daprd hash, an unexpired source-bound authority file, a matching custody receipt and externally prepared fault windows. It runs healthy and real-fault phases sequentially and fails on skips. Fixtures preserve Azure keys, report isolated Dapr cleanup and retained-key limits, and distinguish synthetic engine boundary outcomes from actual provider status/dispatch observations. These fixtures have only been built/discovered. Real custody, private networking/RBAC, service failures, persisted Azure history, rotation and rollback remain unproven until separate environment authority and an actual successful run are supplied. No live pass count, all-copy erasure claim, production eligibility or successor authorization exists.


### Parent checkpoint and external history reconciliation — 2026-11-03

The earlier statements that all source changes were uncommitted and that no history changed describe the implementation agents' actions and an earlier observation. Another actor advanced this repository through `1aec4a7f466cfae7f590703fbde222d39f00d659` to full current HEAD `692da20b403e9fc5e3bb101660cbaf5dab97862c`; the latter now contains the adapter/test/workflow source. The parent and implementation agents made no commit, push, staging, branch or submodule-pointer mutation. Those external commits, including unrelated Aspire work, are preserved. The owning baseline stays `45d29a03d8be155d2251251a5bc6ba42035b672d`; prior test records describe the source states at execution, not a blanket verification of the new unrelated commit. Builds still has only the authorized two-row working-tree catalog delta.

Parent preflight revalidated the original/follow-on normative digests, frozen block, predecessor/qualification identities and the exact two-row catalog delta against the original catalog hash. The native managed-identity sentinel was independently rebuilt and reproduced. The parent removed its fixed `/tmp` debug-file write, retained the failing assertion, added first-chance observation in the isolated child and kept only safe diagnostic categories in parent failure output. The additional observation still found exactly the three client-ID EventSource matches and no client-ID/header-canary matches in first-chance exception output for this path. Builds pass; the diagnostic assertion remains unsatisfied.

A precise [managed-identity diagnostic disposition candidate](../../../archive-v6/implementation/spec-8-6-identity-diagnostics-disposition.md) is prepared for owner decision. It would allow only the configured client identifier in the two named pinned vendor EventSource types. It is not approved or applied. All other diagnostic prohibitions, test obligations and external gates remain. Workflow step 3 acceptance/matrix completion and step 4 review have not been claimed while this sentinel and real Azure conformance remain unresolved.


Parent final commands: `dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` passed with zero warnings/errors. `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll` after the parent sentinel cleanup/first-chance observation again produced 138 total / 137 passed / one failed / zero skipped. The required failing SDK identifier case is preserved. Logs: `/tmp/story86-parent-build.log`, `/tmp/story86-parent-full-unit.log`. No production code behavior changed during this parent verification.

## Approved diagnostic-policy supplement (2026-11-03)

Before changing diagnostic expectations, the interactive user in this Codex task approved exact normative SHA-256 `a0a746aeab4de17c1b1b95cfa37fbf42a119e29af0c7354fe174d09512b389d9` with **“Approve the exact client-ID exception (Recommended)”**. The [exact question, answer, recording UTC and truthful delegation](../../../../implementation-artifacts/story-8-6-identity-diagnostics-owner-approval.json) are retained; no response timestamp or independent reviewer is invented. The [approved policy](../../../archive-v6/implementation/spec-8-6-identity-diagnostics-disposition.md) now joins the story context and accepted boundary register. Only the exact selected managed-identity client identifier in the named vendor events is excepted; complete prohibited-payload and other-channel checks, physical-request/typed-failure sentinel, pins and disabled flags remain. Live authority must bind this supplemental digest. Original frozen intent and approval bytes remain unchanged; no Azure mutation/live-run, Server, production, release or G5 authorization follows.

### Offline implementation evidence for the approved supplement

The exact Release/package-mode Azure adapter unit lane executes **162 tests, zero failures/skips**, including the original native managed-identity subprocess and its typed Unavailable and one-physical-request assertions. Safe retained observation categories are two LogMsalAlways24 and one ManagedIdentityCredentialSelected26 emissions; no raw capture is exported. Added controls cover source/name/event-ID/channel/selection mismatches, another identity, additional fields, raw/URI/base64/hex/JSON canaries across complete payloads, execution-scope isolation and unreadable-payload refusal.

Unit/live observers compile the same classifier. Separately supplied live authority requires the exact policy digest; its five closed-schema checks run without a live fixture in ordinary CI. The workflow keeps every existing live case and raises the offline unit discovery floor to 162. Exact commands, source/file/approval hashes, Release build and focused schema/workflow/scanner results are retained in `/tmp/tenants-release-20261103-07JciR/eventstore-approved-identity-policy-handoff.json`. These are local offline checks at source `e97582bf43ffe8c2f7d958dd470a242c21bd4908` plus the preserved shared working delta, not a CI receipt or Azure custody/conformance claim. Vendor pins and disabled logging switches remain unchanged; Azure mutations/live execution, Server, production, release and G5 remain separately gated.

## Resumed local verification and matrix coverage — 2026-11-03

All seven frontmatter context files were loaded before changes. The previously implemented companion, test projects, workflow, solution entries, friend access and accepted boundary register are present at source `16dff1f018e8a68a9d244975e8228d96429eb61c`. This resume changed no runtime adapter behavior: it aligned the unit discovery floor and its package guard from 187 to the observed 189, documented the live authority's required `DiagnosticPolicyDigest` and duplicate-property refusal, and reconciled these local task/evidence notes. Existing unrelated working-tree changes and Builds/Platform state were preserved. No staging, commit, branch, push, dependency, submodule or Azure mutation was performed. Original `baseline_commit`, frozen intent, normative approval bytes, goldens, release inventory and non-packability remain unchanged.

The SDK/runtime are 10.0.403/10.0.14. All commands below ran locally from the repository root. The current Azure graph remains Core 1.64.0, Identity 1.21.0, Keys 4.10.2 and transitive Microsoft.Identity.Client 4.92.0. `python3 /tmp/story86-resume-preflight.py` passes 15 checks covering the five normative ranges, incorporated base/predecessor/qualification full-file identities, frozen block/original baseline, effective authority, original catalog at its exact approved Builds object, and the three current Azure pins/nupkg hashes. The original catalog hash binds its CRLF checkout; the verifier reconstructs those exact bytes from Git's LF blob. This does not claim the externally advanced current catalog/gitlinks still equal the original approval-time objects.

| Exact command | Observed result |
|---|---|
| `aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` | Exit 0; AppHost lifecycle baseline started. |
| `aspire describe --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive --format Json` | Exit 0; security was Running/Unhealthy and dependent applications were Waiting. No whole-topology readiness claim. |
| `aspire stop --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` | Exit 0; the started AppHost was stopped before builds. |
| `python3 /tmp/story86-resume-preflight.py` | PASS, 15 checks; retained output `/tmp/story86-resume-preflight.log`. |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll` | PASS, **189 total / 189 passed / zero failed/skipped**; includes the real pinned SDK subprocess sentinel and its one-physical-request/typed-failure assertions. |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -class Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.AzureIdentityAuthoritySchemaTests` | PASS, **15 total / 15 passed / zero failed/skipped**; offline schema/observer checks only, no live fixture or Azure call. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -preEnumerateTheories -list tests` | 27 discovered: the 15 offline checks above plus **12 unexecuted Azure cases** (11 healthy/boundary cases and one prepared-real-fault case). Discovery supplies no service proof. |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll` | PASS, **1,021 total / 1,021 passed / zero failed/skipped**. |
| `dotnet build tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.dll` | PASS, **31 total / 31 passed / zero failed/skipped**; real isolated Dapr state/lifecycle lane with fake crypto, not Azure custody. |
| `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll -method Hexalith.EventStore.PayloadProtection.Tests.AadPathTests.V029_InertPlatformNormalizer_FailsClosedThroughCoreWriteSeams` | PASS, **1 total / 1 passed / zero failed/skipped**. |
| `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors. |
| `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Packaging.ReleasePackageManifestTests` | PASS, **152 total / 152 passed / zero failed/skipped**; includes the updated 189-case floor, live authority/skip gates and unchanged 14-package inventory. |
| `dotnet build src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` | PASS, zero warnings/errors; existing Azure consumer graph builds. |
| `node scripts/payload-protection/verify-golden-vectors.mjs` | PASS V001–V003; Node v26.4.0 / OpenSSL 3.5.7, original normative/envelope/wrapper hashes reproduced. |
| `python3 scripts/payload-protection/verify-golden-vectors.py` | PASS V001–V003; Python 3.14.4 / cryptography 46.0.5 / OpenSSL 3.5.5, same original hashes reproduced. |
| `actionlint .github/workflows/payload-protection-azure.yml` | PASS, exit 0. |
| `git diff --check` | PASS, exit 0. |

Build/run logs are disposable local files `/tmp/story86-resume-{unit,live,core,dapr,contracts,apphost}-build.log` and `/tmp/story86-resume-{unit,core,dapr,packaging}.log`. The offline schema result and live discovery were observed directly in the tool session. Evaluated dependency graphs are `/tmp/story86-resume-{adapter,unit,live}-graph.json`, produced separately with each exact command:

```bash
UseHexalithProjectReferences=true dotnet list src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/Hexalith.EventStore.PayloadProtection.AzureKeyVault.csproj package --include-transitive --format json --no-restore
UseHexalithProjectReferences=true dotnet list tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj package --include-transitive --format json --no-restore
UseHexalithProjectReferences=true dotnet list tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.csproj package --include-transitive --format json --no-restore
```

The local CycloneDX 1.6 inventory derived from those graphs has 65 components at `/tmp/story86-resume-dependencies.cdx.json`, SHA-256 `54205121b3c8069c9e0f35f2b5e2448c7f08a1084d21b51b2052718fb75ac4a5`. It is dependency evidence, not release provenance or a committed evidence packet. Living primary sources were reread: Microsoft's [2025-07-01 Wrap Key](https://learn.microsoft.com/en-us/rest/api/keyvault/keys/wrap-key/wrap-key?view=rest-keyvault-keys-2025-07-01), [2025-07-01 Unwrap Key](https://learn.microsoft.com/en-us/rest/api/keyvault/keys/unwrap-key/unwrap-key?view=rest-keyvault-keys-2025-07-01), [key types/algorithms](https://learn.microsoft.com/en-us/azure/key-vault/keys/about-keys-details), and [deterministic credential guidance](https://learn.microsoft.com/en-us/dotnet/azure/sdk/authentication/best-practices). Their versioned POSTs and credential guidance remain compatible with the approved fixed profile; no new service profile or dependency was selected.

| Owning I/O matrix row | Passed local coverage | Unexecuted external coverage |
|---|---|---|
| Startup | Options/profile/readiness cases V090/V091/V098/V104/V105 validate the closed profile, passive registration, fresh 32-byte probe, fixed-time comparison and owned-array clearing. Offline authority/observer checks pass. | Actual managed identity/RBAC/private-network custody and real Azure readiness probe. |
| Wrap/rewrap | V059/V061 plus the engine lane pass current/retained exact-target binding, monotonic freshness, expired-selection refusal, returned `kid` validation and unchanged envelope mechanics. | Real Azure version rotation/rewrap and persisted inventory completeness. |
| Historical unwrap | V060/V083/V084/V091 plus compatibility/lifecycle regressions pass exact-version-only reads, mismatches and typed refusal without inferred deletion. | Real retained Azure-wrapped event/snapshot restart and historical reads. |
| Fault/cancellation | V078/V080–V089/V097, diagnostic-policy controls and the native SDK sentinel pass ownership/clearing, total budget, one physical identity request, no CAE replay, constructive failures and conservative Ambiguous reconciliation. | Actual provider 401/403/404/disabled/expired behavior and externally prepared 429/5xx/timeout/DNS windows, dispatch observations, recovery and live diagnostic checks. |
| Restart/rotation/rollback | 1,021 engine tests and 31 real-Dapr tests pass the predecessor state, lifecycle, persisted recovery and retention behavior using fake crypto. | The Azure persisted event/snapshot restart, real KEK rewrap and ReadOnly rollback scenario remains discovered only. No Server/Parties or all-copy erasure proof. |

The exact-authority preflight acceptance criterion passes locally. No CI run URL, separately supplied Azure environment authority/custody receipt, Azure call, live pass count or conformance acceptance exists for this resume. Security-sensitive owned HTTP/TLS transport, diagnostic deployment behavior and real service liveness remain qualification risks; unknown wrap outcomes may remain pending indefinitely by design. The real-service and completion-review acceptance criteria stay open. This evidence grants no 8.7, Server, production, release, G5 or Azure mutation/live-run authority.

After those test/build runs, another actor advanced HEAD to `bca57ab16802ba1b91f744c2c6b9c73259bdbdcc` and staged the shared working changes, including the 8.6 files. The implementation/parent agents performed no history or staging mutation and preserved that index state. The external commit changes unrelated routing, native-source metadata and stream behavior; it changes none of this story's companion/core/unit/live/Dapr-test sources, workflow, package guard or owning spec. The 15 authority/pin checks still pass at that HEAD, but the build/test results above remain explicitly bound to tested source `16dff1f018e8a68a9d244975e8228d96429eb61c` plus its preserved working delta, not a blanket verification of the unrelated external commit. This reconciliation paragraph is an additional unstaged documentation edit; the externally staged snapshot is left intact.

## Vault-name correction and current verification — 2026-11-03

Verified source is `87ace6a7b3150ef3154cb1d0973ad96b60cc3f6f` plus the four-file vault-name correction below. The owner requested pushing pending changes during this resume; the parent committed and pushed the existing Admin authorization changes as that source revision, then resumed Story 8.6. Later fast-forward synchronization to `2253b733539a84f436443d3b4996ce2136437bef` changes only two unrelated native-source metadata test files. The evidence below describes the tested source and story delta, not a blanket verification of concurrent work. Unrelated working changes remain preserved.

`AzureKeyVaultOptionsValidator.VaultNamePattern` previously accepted consecutive hyphens, contrary to the approved URI grammar requirement and Microsoft's [Key Vault naming rules](https://learn.microsoft.com/en-us/azure/azure-resource-manager/management/resource-name-rules#microsoftkeyvault). The new V104 registration theory reproduced the defect before the fix: three cases, two passed and the invalid-name case failed. The validator now rejects consecutive hyphens. Three theory cases exercise minimum-length and maximum-length valid names and an invalid consecutive-hyphen name across all three approved cloud suffixes. Invalid registration leaves the service collection empty and returns the existing constant error. The Azure workflow and its package guard now require 192 adapter cases. No provider dependency, authority bytes, frozen intent, original baseline, release inventory or packability changed.

Before edits, `aspire start`, `aspire describe` and `aspire stop`, each with `--apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` (and `--format Json` for describe), exited zero. Security was Starting and dependent apps Waiting; this is a lifecycle baseline, not topology readiness.

All four affected test projects were built individually with `dotnet build <project.csproj> --configuration Debug -p:UseHexalithProjectReferences=true -m:1`; every build had zero warnings/errors. The four exact project paths are:

- `tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj`
- `tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.csproj`
- `tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj`
- `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj`

| Exact verification command | Current result |
|---|---|
| `python3 /tmp/story86-resume-preflight.py` | PASS: 15 approval/frozen/predecessor/catalog/pin/package checks; output `/tmp/story86-current-preflight.log`. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll` | PASS: 192 total, zero failed/skipped. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll` | PASS: 1,021 total, zero failed/skipped. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.dll` | PASS: 31 total, zero failed/skipped, 159.353 seconds; real Dapr, fake crypto. |
| `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll -method Hexalith.EventStore.PayloadProtection.Tests.AadPathTests.V029_InertPlatformNormalizer_FailsClosedThroughCoreWriteSeams` | PASS: one total, zero failed/skipped. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -class Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.AzureIdentityAuthoritySchemaTests` | PASS: 15 total, zero failed/skipped; offline only. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -preEnumerateTheories -list tests` | 27 discovered: 15 offline cases above and 12 unexecuted Azure cases. |
| `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --verbosity quiet` | PASS: zero warnings/errors. |
| `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Packaging.ReleasePackageManifestTests` | 152 total: 151 passed, one pre-existing unrelated governance timeout assertion failed, zero skipped. |
| `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -method '*ReleasePackageManifestTests.Azure_payload*' -noLogo` | PASS: four Azure package/workflow guards, zero failed/skipped. |
| `node scripts/payload-protection/verify-golden-vectors.mjs`; `python3 scripts/payload-protection/verify-golden-vectors.py` | Both PASS V001–V003; original normative/envelope/wrapper hashes reproduced. |
| `actionlint .github/workflows/payload-protection-azure.yml`; `git diff --check` | PASS. |

The broad package-guard failure is `Semantic_release_governance_job_is_unique_unconditional_and_blocking`: [the CI job](../../../../../.github/workflows/ci.yml) has `timeout-minutes: 45`, while its existing assertion expects `timeout-minutes: 10`. Both values already exist at tested source `87ace6a7b3150ef3154cb1d0973ad96b60cc3f6f`. The story's focused Azure guards pass; the unrelated gate was not weakened or repaired as part of this correction. The exact failing command and result remain separately recorded above.

Disposable run logs are `/tmp/story86-current-{unit-final,core,dapr,invariant,live-final-offline,packaging,packaging-azure}.log`, with corresponding build logs. Fresh adapter/unit/live dependency graphs retain Core 1.64.0, Identity 1.21.0 and Keys 4.10.2. The derived CycloneDX 1.6 inventory has 65 components at `/tmp/story86-current-dependencies.cdx.json`, SHA-256 `d33985d137a2d0f404426c88ab4bcba4c90343044661df63b7163c90d2feb640`; it is disposable dependency evidence, not release provenance.

The authorized live switch, authority path/hash, custody-receipt path, source revision, phase and protected authority/custody JSON inputs are all unset or empty. No Azure request, live fixture, provisioning or fault mutation ran. The parent requested the approved authority and matching custody-receipt paths from the owner. Real-service matrix coverage, a successful conformance receipt and completion review remain pending; Story 8.6 stays `in-progress`. No 8.7, Server, production, release or G5 authority is inferred.

## Continuation and environment handoff — 2026-11-06

The owner resumed Story 8.6 and answered "I dont know" when asked where the existing approved environment-authority and custody-receipt documents were stored. This supplies no environment authority. At activation the repository was clean at `8863d63864a8ca9d69fd27431719d4a5a707f6fa`; the original `baseline_commit`, frozen intent and approved normative bytes remain unchanged.

All eight local live-run/authority/custody/source/phase inputs listed in the previous checkpoint remain unset or empty. A workspace filename search found no Azure authority/custody JSON. The Azure CLI is installed; `az account show --query '{state:state,userType:user.type,isDefault:isDefault,cloud:environmentName}' --output json` reports an enabled default AzureCloud **user** login. That cached context does not establish a conformance workload identity or custody. No `AZURE_`, `ARM_`, `IDENTITY_` or `MSI_` environment configuration was present. Existing Azure deployment documentation describes supplementary ACA artifacts and does not identify this story's isolated conformance environment. These are local observations; they do not establish whether a suitable environment exists elsewhere.

The remaining work is environment preparation and real-service qualification. The [approved exception, section 7](../../../archive-v6/implementation/spec-8-6-crypto-boundary-amendment.md#7-acceptance-and-external-authority) states: "Missing environment authority leaves live conformance and story completion pending." The following handoff makes the missing prerequisite explicit; it is neither a provisioning instruction nor a custody attestation:

1. The environment owner identifies the authorized subscription, region, resource scope, budget and named provisioning/security/operations authority. Reuse requires verification of the same isolated profile; a cached user login does not select resources or authorize their mutation.
2. Under that separate scope, prepare an ephemeral private Linux x64 managed-identity runner, an ordinary Premium vault with provider-generated non-exportable RSA-HSM-3072 versions, 90-day retention and purge protection, private endpoint/DNS, disabled public access and trusted-service bypass, and a diagnostic sink. Runtime metadata-read/wrap/unwrap permissions are key-scoped; provisioning uses a separate identity. Prepare distinct retained initial/rotation/disabled/expired versions, an absent version identifier, a denied test identity, and the externally operated fault controller described in the [live-run guide](../../../../../tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/README.md).
3. Immediately before an authorized run, the operator produces the exact [authority schema](../../../../../tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/AzureLiveAuthority.cs) and matching [custody receipt](../../../../../tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/AzureCustodyReceipt.cs) from observed controls. Bind the actual checkout revision, approved design/correction/diagnostic digests, receipt hash and short-lived UTC authority/fault windows. Keep private resource identities in protected inputs. Do not manufacture receipts from assumed settings or commit them to the repository.
4. Supply the protected `payload-protection-azure-conformance` environment and `payload-protection-azure-private-ephemeral` runner group used by the existing [workflow](../../../../../.github/workflows/payload-protection-azure.yml). The ordered gate runs 11 healthy/boundary cases and one prepared-fault case, requires zero skips, and retains the commands, results and CI URL. Only isolated Dapr resources are cleaned up; all Azure key versions remain retained. Review actual custody, persisted history, failures, rotation, rollback and diagnostic evidence before considering completion or a separate 8.7 decision.

No Azure conformance, provisioning, identity/network/key/fault mutation or remote workflow dispatch ran during this continuation. The story remains `in-progress`; real-service acceptance and the workflow's completion review remain open.

### Current local verification

Verified source is `8863d63864a8ca9d69fd27431719d4a5a707f6fa`, SDK/runtime `10.0.403` / `10.0.14`. The existing local implementation required no runtime or dependency edits. All seven frontmatter context files were loaded. The parent independently inspected the approval verifier, test output and this continuation's documentation diff. An unrelated concurrent edit to `spec-6-4-projection-cost-and-sequence-guard-implementation.md` was preserved. No staging or Git history mutation was performed.

Each exact command below ran from the repository root. All five builds passed with zero warnings/errors:

```bash
dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet build tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet build tests/Hexalith.EventStore.PayloadProtection.Tests/Hexalith.EventStore.PayloadProtection.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet build tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1
```

| Exact verification command | Result |
|---|---|
| `python3 /tmp/story86-resume-preflight.py` | PASS: 15 exact approval/frozen/predecessor/catalog/pin/package checks. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests.dll` | PASS: 192 total, zero failed/skipped. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -class Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.AzureIdentityAuthoritySchemaTests` | PASS: 15 total, zero failed/skipped; offline only. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.dll -preEnumerateTheories -list tests` | 27 discovered: 15 offline checks and 12 unexecuted Azure cases. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll` | PASS: 1,021 total, zero failed/skipped. |
| `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 dotnet tests/Hexalith.EventStore.PayloadProtection.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.Tests.dll -method Hexalith.EventStore.PayloadProtection.Tests.AadPathTests.V029_InertPlatformNormalizer_FailsClosedThroughCoreWriteSeams` | PASS: one total, zero failed/skipped. |
| `dotnet tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.dll` | PASS: 31 total, zero failed/skipped, 162.999 seconds; real Dapr, fake crypto. |
| `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net10.0/Hexalith.EventStore.Contracts.Tests.dll -method '*ReleasePackageManifestTests.Azure_payload*' -noLogo` | PASS: four focused Azure package/workflow guards, zero failed/skipped. |
| `node scripts/payload-protection/verify-golden-vectors.mjs` | PASS V001–V003; original normative/envelope/wrapper hashes reproduced. |
| `python3 scripts/payload-protection/verify-golden-vectors.py` | PASS V001–V003; same original hashes reproduced. |
| `actionlint .github/workflows/payload-protection-azure.yml` | PASS, exit 0. |
| `git diff --check` | PASS, exit 0. |

Disposable logs are `/tmp/story86-20261106-{preflight,unit-build,unit,live-build,live-offline,live-discovery,core-build,core,invariant,dapr-build,dapr,contracts-build,packaging-azure,node-goldens,python-goldens,actionlint}.log`. The parent verified that all five environment-handoff links resolve. This continuation ran focused Azure package guards; it does not replace the earlier separately recorded broad package-guard result.

Fresh adapter/unit/live graphs were each produced with `UseHexalithProjectReferences=true dotnet list <project.csproj> package --include-transitive --format json --no-restore`, using the exact companion and two Azure test project paths above. The graphs retain Azure.Core 1.64.0, Azure.Identity 1.21.0, Azure.Security.KeyVault.Keys 4.10.2 and transitive Microsoft.Identity.Client 4.92.0. The ordinary pinned restore fetched an initially absent cached Keys package; all three approved nupkg hashes then passed. Local graphs are `/tmp/story86-20261106-{adapter,unit,live}-graph.json`; the 65-component CycloneDX inventory is `/tmp/story86-20261106-dependencies.cdx.json`, SHA-256 `d33985d137a2d0f404426c88ab4bcba4c90343044661df63b7163c90d2feb640`, reproducing the previous inventory. These are disposable dependency observations, not release provenance or committed evidence packets.

The owning matrix's local startup/wrap/unwrap/fault/restart checks pass as described in the earlier coverage table. Its real Azure columns remain unexecuted. There is no CI run URL or real-service conformance receipt for this continuation. Missing external acceptance prevents advancing to completion review. Owned HTTP/TLS transport, deployment diagnostics and actual service custody/liveness remain qualification risks; unknown wrap outcomes may remain pending indefinitely by design. The original baseline, frozen intent, authority bytes, 14-package inventory and `in-progress` status are preserved.


## Migrated epic acceptance criteria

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

## Prior builds


### spec-8-6-crypto-boundary-amendment.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-6-crypto-boundary-amendment.md

# Story 8.6 Scoped Azure SDK Exception Candidate

The interactive project owner approved this exact content on 2026-11-03 and requested a stop before implementation. The approval record below governs local implementation on resume. The October Dapr amendment remains unapproved and its bytes are preserved.

<!-- HX-PP-AZURE-EXCEPTION-BEGIN -->

## 1. Authority and scope

This supplementary design applies only to Story 8.6's companion adapter. It preserves base normative SHA-256 `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`, base full-file SHA-256 `542f0b6e4ebe24c02a403ed7af511a03d1a4b6ef5c83b789254fbb055a563c82`, approved lifecycle amendment SHA-256 `a853201a6df1e8e88730a40a582b87e20c5e5cf7a223f01ca905e9c9ee7df94d`, and effective engine authority `eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9`.

The owning source baseline is `45d29a03d8be155d2251251a5bc6ba42035b672d`. Existing 8.4 compatibility and 8.5 lifecycle evidence may be accepted as predecessors for additive companion development only after explicit owner disposition and subsequent affected regression checks. This candidate does not relabel their local results as CI or Azure conformance. No engine wire/state schema, approved-spec digest field, fixture, policy contract or public Contracts signature changes.

The exception narrows base sections 5/11/16 and PF-01 to the exact operation/path/package profile below under PRD 8.4 and AD-34. It permits Azure SDK metadata access and fixed remote wrap/unwrap requests because the investigated Dapr profile lacks required guarantees. It does not approve the broader October draft, other provider operations, Server activation, publication, deployment, Parties mutation or G5.

Incorporated planning identities (SHA-256, except the exact Builds Git object):

| Subject | Identity |
|---|---|
| Owning 8.6 frozen block (including tag lines) | `7fe1ee3af25c7199c16a510fc9e5cac210581fe94ef5030a364c04525c86cbff` |
| 8.4 predecessor specification | `1d82b6509b4ce24275988b2aa6251e56e3ad5d8302d7a81fa1caadf1fbca778b` |
| 8.5 predecessor specification | `82a257ca8b52dbe8a86f97dfc53280c389104444a112264e03e86937221e165c` |
| Qualification assessment | `c8c39f39ee4aa7d7991d68da0ee40bff6a8429ad5a79ba2477b20ee48e2ccb72` |
| Current Builds central catalog | `bade7f129df947377a7527c31f2fdc335e310700924c6acf2c88f79ea53fd1a1` |
| Builds gitlink | `6585f5860e87c146c26aa066d3a52b94eb56f271` |

## 2. Missing guarantees and alternatives

The qualification assessment binds Dapr 1.18.7 source `b32a815fa2260983e181b95272ea555fe17d3895`, executable SHA-256 `e988a6f53abec017fc9ebcb4f89de9bed11bce005eb49bd8e85e8d3d6adbf488`, components-contrib 1.18.6 source `eac9e31dd14cd798c9996aae30818b572aa12c59`, and Dapr.Client 1.19.0. The isolated executable returned 501/ERR_API_UNIMPLEMENTED for get-key/wrap/unwrap. Tagged source additionally loses full HSM/profile metadata and constructive provider failure details; a build flag alone does not close qualification.

Alternatives considered: stock streaming encryption changes frozen pdenc-v2; a secret store supplies no cryptographic operation; enabling/augmenting the tagged Dapr implementation requires a separately qualified runtime/component; deferral supplies no adapter. The user selected preparation of this bounded SDK exception. No Dapr failure can select it dynamically: it is the explicitly registered Azure backend, or the operation fails.

## 3. Operations and isolation

Only these data-plane operations are allowed, all with explicit stable API `2025-07-01` and the configured ordinary-vault origin:

| Operation | Implementation | Required binding |
|---|---|---|
| Current or exact-version metadata | `KeyClient.GetKeyAsync`; `KeyClientOptions.ServiceVersion.V2025_07_01` | Configured vault/key and returned exact version; never list/query-all |
| Fresh or retained-target wrap | Azure.Core `HttpPipeline` POST `/keys/{name}/{version}/wrapkey` | Explicit validated version, `alg=RSA-OAEP-256`, exactly 32 input bytes; exactly 384 output bytes and matching returned `kid` |
| Historical unwrap | Same SDK pipeline POST `/keys/{name}/{version}/unwrapkey` | Recorded exact version, bounded 384-byte wrapped input, exactly 32 output bytes and matching returned `kid` |

The public cryptography client can use local public-key wrapping; its remote-only constructor is internal. Consequently the two POSTs use public Azure.Core pipeline primitives with bounded owned JSON buffers. No reflection, patched SDK, local RSA, arbitrary URL, alternate algorithm or HTTP fallback exists. Request shape is exactly `alg`/`value`; nonce/tag/AAD stay in the unchanged engine. TLS remains validated and redirects are refused.

Metadata `KeyClient` keeps authentication-challenge resource verification enabled. The custom crypto pipeline uses public `BearerTokenAuthenticationPolicy` with a fixed deployment-cloud vault scope; it never reuses an internal SDK challenge policy or accepts provider-supplied authority/resource/scope. The fixed suffix/audience pairs are `.vault.azure.net` / `https://vault.azure.net/.default`, `.vault.usgovcloudapi.net` / `https://vault.usgovcloudapi.net/.default`, and `.vault.azure.cn` / `https://vault.azure.cn/.default`. Only the pair matching the approved deployment cloud is accepted. A crypto 401 is denial, without challenge-driven retargeting or credential fallback.

Runtime provider code is confined to these files under `src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/`: `AzureKeyVaultPayloadProtectionBackend.cs`, `AzureKeyVaultMetadataClient.cs`, `AzureKeyVaultDataPlane.cs`, `AzureKeyVaultWireCodec.cs`, `AzureKeyVaultOwnedRequestContent.cs`, `AzureKeyVaultSafeTransport.cs`, `AzureKeyVaultCredentialFactory.cs`, `AzureKeyVaultFailureClassifier.cs`, `AzureKeyVaultPayloadProtectionOptions.cs`, `AzureKeyVaultOptionsValidator.cs`, `AzureKeyVaultKeyProfile.cs`, `AzureKeyVaultReadinessProbe.cs`, `AzureKeyVaultServiceCollectionExtensions.cs`, and the project file. Supporting pure types follow one type per file within that project and introduce no provider calls or additional capability.

Tests are confined to `tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.Tests/` and `tests/Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests/`; their mock transport/credentials cannot be selected through runtime configuration. Workflow path: `.github/workflows/payload-protection-azure.yml`. Scope additionally permits the solution entry, explicit companion/test friend access in the core project, existing package/lane guard updates, the two central catalog additions below, and owning story/boundary documents. No SDK reference enters Contracts, the engine, Server, domain libraries or linked/generated runtime inputs.

## 4. Dependencies and catalog edits

All application/test references remain versionless and the companion remains `IsPackable=false`. Proposed direct dependencies are the three exact packages below; metadata inspection selected their `net10.0` assemblies. Identity is already centrally pinned; the two additions are Azure.Core and Keys in `references/Hexalith.Builds/Props/Directory.Packages.props`. Approval must explicitly include these two owning-submodule edits. Do not move pins into the root import wrapper or edit other catalog entries.

| Package/version | Downloaded nupkg SHA-256 | NuGet repository source commit |
|---|---|---|
| Azure.Security.KeyVault.Keys 4.10.2 | `9c9411314aedb651e83f33dcababa87201d5b1deebaf5288edcd16daa3e71d8f` | `94d96d1ca05657c51326df85d11ec829a89b85fd` |
| Azure.Identity 1.21.0 | `47712e11f5016aa55617b4330b8943e4ef1fb1f9875bbb5857ae9fcaeee57a0d` | `f7400e4471111bf7f2154834022786119acbdd77` |
| Azure.Core 1.54.0 | `28f7a981751c03b2931775ba9e6fb14b366ebfd8751b367cd0a0fab2c51723a6` | `01ff3af0100f62575b20fba4730c77e92713a168` |

Exact proposed catalog additions:

```xml
<PackageVersion Include="Azure.Core" Version="1.54.0" />
<PackageVersion Include="Azure.Security.KeyVault.Keys" Version="4.10.2" />
```

Record the evaluated transitive graph, assembly/file versions, resolved hashes and SBOM during implementation. Central transitive pinning may affect other existing Azure consumers: inspect that evaluated impact and run affected checks before accepting the catalog edits. An unexpected version downgrade or incompatible graph returns to review; no unrelated upgrade is authorized. Current 14-package release inventory remains unchanged.

## 5. Configuration, credentials and readiness

Keep the base closed `EventStore:PayloadProtection:AzureKeyVault` fields: `VaultUri`, `KeyName`, `ManagedIdentityClientId`, fixed `ExpectedKeySize=3072`, fixed `WrapAlgorithm=RSA-OAEP-256`, `KeyVersionRefreshInterval` default five minutes/max one hour, and positive `RequestTimeout` default ten seconds/max 30 seconds. Effective requests also obey the enclosing ten-second engine budget. Unknown fields fail closed. Only exact Development is development; missing/null/empty environment is Production and custom names are non-development. URI/key grammar, TLS, approved cloud suffix and token audience must agree; there is no configurable arbitrary credential/token endpoint.

Always use a deterministic system-assigned or explicitly selected user-assigned `ManagedIdentityCredential`, including Development in this first implementation. Do not add a developer/default credential chain. Configure authentication and data-plane retries to zero under the existing executor. Runtime privileges remain exactly metadata-read/wrap/unwrap at the selected key scope, with no management, export, secret or certificate permission. Separate provisioning evidence must establish the ordinary Premium vault, provider-generated non-exportable HSM key, 90-day retention/purge protection, private endpoint/DNS, disabled public/trusted-service bypass and diagnostic sink; metadata alone cannot prove origin, RBAC or network custody.

Readiness validates exact vault/key/version, enabled/time-valid RSA-HSM-3072, non-exportability and exactly wrap/unwrap operations. It then runs a fresh 32-byte remote wrap/unwrap probe under one bounded phase, fixed-time compares and clears all owned arrays. Missing or contradictory profile evidence refuses readiness; it cannot synthesize an HSM/profile assertion from the public modulus. Existing PF-02/lifecycle/fence readiness remains engine-owned. Backend registration uses the base companion extension signature and grants no Server replacement/automatic enablement.

Current metadata selection uses bounded monotonic freshness; new wraps cannot use an expired selection after refresh failure. Retained-target wrap and historical unwrap validate their exact version independently of the current alias. Current-version changes never rewrite immutable payloads or retire old KEKs.

## 6. Failure, reconciliation, buffers and diagnostics

Reuse the existing executor, breaker, lifecycle and local-operation retention. There is one effective three-attempt/ten-second budget with no nested SDK retries. Caller cancellation propagates. Typed authentication/configuration/401/403 denial is permanent. Proven pre-dispatch token/transport transients and affirmative service rejections such as throttling may return Unavailable with a structurally parsed, bounded Retry-After. Post-dispatch wrap timeout/network/5xx uncertainty is Ambiguous; neither text nor a generic status proves absence. Certificate/hostname failures refuse readiness and do not retry. Malformed response, algorithm/ID/version/length mismatch, provider 404 or disabled/expired state without authoritative deletion proof returns ConsistencyMismatch. No provider condition independently manufactures lifecycle deletion.

`ReconcileAsync` returns Ambiguous whenever exact operation completion/absence cannot be established. This candidate adds no in-memory or durable result journal, no provider query capability and no wrap replay exception. Lost wrap responses, restarted pending creates and unknown rewrap outcomes may therefore remain indexed/operator-required indefinitely; prior material is retained and irreversible completion withheld. Approval accepts this liveness limitation, not automatic crash recovery.

Engine inputs remain engine-owned. Copy mutable SDK/transport inputs, retain them until actual async completion even after timeout, and return fresh owned arrays. Bounded UTF-8 request/response buffers and base64url scratch containing DEKs are cleared on success, malformed result, cancellation, abandonment and disposal. Crypto messages set `HttpMessage.BufferResponse=false` and use the owned `RequestContent` subclass, not string/BinaryData convenience content. Read at most 65,536 response bytes into owned buffers and reject excess. Parse sensitive values with `Utf8JsonReader` over owned spans, without a retained JsonDocument or immutable plaintext/base64 DEK string. Reuse late-result draining before cache-clear acknowledgement.

Disable SDK content/logging/distributed tracing and unsafe identity logging. The owned HTTP transport must suppress/filter provider URI/header/body/token/exception emission through ambient HTTP instrumentation as well as SDK diagnostics. Expose only existing safe fingerprints, closed outcomes and bounded operation counts/timings. Sentinel tests must attach SDK, HTTP, activity, metric, log and exception observers; a host that cannot meet this diagnostic boundary cannot claim conformance.

## 7. Acceptance and external authority

Local implementation includes unit transport/profile/failure/cancellation/zeroing/no-leak tests and the existing core, compatibility, lifecycle, golden, invariant, package/lane and dependency guards. Tests verify emitted versioned POSTs/API version and remote response `kid`, rather than accepting successful SDK calls as proof of remote execution.

Real custody/conformance requires a separately authorized isolated Azure environment and named resource/identity/network/fault/cleanup scope. Live history/fault/rotation/rollback tests must read persisted event/snapshot/key end-state through its owning Dapr boundary, preserve historical keys/readers, record cleanup/retention limits and distinguish online invalidation from all-copy erasure. Default local work cannot provision Azure or pass this gate by skipping or mocking it. Missing environment authority leaves live conformance and story completion pending.

## 8. Exception ownership, review and removal

Owner: EventStore payload owner with Architecture, Security, Operations, Release and Test owners. Exact-content approval must identify the approving human and roles accurately; one person holding several roles is not independent review. The explicit decision must cover this exception, additive 8.6 implementation, predecessor disposition and the two catalog edits. Route selection, silence, prior digest approval and a status label supply none of those decisions.

After approval, move only the matching unresolved row into the accepted-exception register, link this exact normative digest and the source-bound qualification assessment, and hand the exact operation/path/version limits to Story 3.17's inventory/guard. It remains a preliminary register, without a whole-platform conformance claim.

Re-review on runtime/client/component/SDK/API/credential/profile/path/operation changes or new relevant Dapr capability. Remove the exception only when a released, identified Dapr profile supplies every required metadata/version/remote-operation/typed-failure/retry/custody/no-leak guarantee and passes the same real-service compatibility/rotation/rollback suite under an approved migration. No automatic transport switch follows an upgrade.

<!-- HX-PP-AZURE-EXCEPTION-END -->

## Approval state

Approved on 2026-11-03 by Administrator, the interactive project owner, through “approve and stop” at the checkpoint expressly covering this specification, the exact exception and its two named central catalog edits. This is a single-maintainer-attested owner decision, not independent review. The approved normative digest remains `fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394`; normative bytes and incorporated identities are unchanged.

The decision accepts the exact bound 8.4/8.5 evidence for additive 8.6 development under the candidate's regression conditions, the scoped SDK/API design and conservative reconciliation limitation, and the two specified catalog additions. It authorizes local implementation when the user resumes the workflow. No dependency/catalog or accepted-register edit has been applied. Azure resource authority, live conformance, production custody, Server enablement, release, later-story authorization and G5 remain separate. The session stops with the owning story `ready-for-dev`.

## Validation record

Package downloads, hashes, exact SDK source and dotnet-inspect queries are recorded in the qualification assessment. Approval-time verification reproduced the normative digest, owning frozen-block digest, both predecessor hashes, qualification hash, current catalog hash and Builds gitlink. No repository dependency, accepted register entry or provider resource was changed while preparing or recording approval of this candidate.

### spec-8-6-azure-core-pin-correction.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-6-azure-core-pin-correction.md

# Story 8.6 Azure.Core Pin Correction Candidate

The interactive project owner approved this exact correction on 2026-11-03 and directed continuation of Story 8.6. The original exception and this supplementary correction jointly govern local implementation. No catalog or runtime edit had been applied at approval.

<!-- HX-PP-AZURE-CORE-CORRECTION-BEGIN -->

## Authority and exact correction

This candidate supplements only section 4 of the approved [Azure SDK exception](../../../archive-v6/implementation/spec-8-6-crypto-boundary-amendment.md), normative SHA-256 `fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394`. It has no implementation authority until the project owner approves this exact normative digest. Preserve the original approval bytes and owning story frozen block, SHA-256 `7fe1ee3af25c7199c16a510fc9e5cac210581fe94ef5030a364c04525c86cbff`.

If approved, replace only the proposed Azure.Core 1.54.0 dependency with **Azure.Core 1.64.0**. The exact two catalog additions in `references/Hexalith.Builds/Props/Directory.Packages.props` become:

```xml
<PackageVersion Include="Azure.Core" Version="1.64.0" />
<PackageVersion Include="Azure.Security.KeyVault.Keys" Version="4.10.2" />
```

Azure.Identity remains 1.21.0. Application and test references stay versionless. Do not change the root import wrapper, central transitive pinning, any other catalog row, or the 14-package release inventory. The catalog before these additions remains SHA-256 `bade7f129df947377a7527c31f2fdc335e310700924c6acf2c88f79ea53fd1a1`, at Builds gitlink `6585f5860e87c146c26aa066d3a52b94eb56f271`.

The replacement Azure.Core nupkg SHA-256 is `9be017250bb72642f895364aa86b28e2d752097b9c5d5d8cc1112a2e27c513b7`; its nuspec declares source commit `254a1b693af968afee40958e77d0762b44a1b13c`. The inspected net10.0 assembly version is 1.64.0. Keys and Identity retain their approved package/source identities. Only Azure.Core's dependency version, package identity and source identity supersede the old section 4 values.

## Preserved scope and implementation conditions

All original operation, path, API-version, credential, custody, buffer, diagnostic, retry, reconciliation, predecessor, ownership and acceptance restrictions continue to apply. Engine normative/effective authority, wire/state schemas, Contracts, Server enablement and packability do not change. No approval of Azure mutations, live qualification, production, release, later stories or G5 follows from this correction.

The SDK defaults require deliberate handling: the inspected bearer-token source can process a CAE challenge and resend independently of the ordinary retry policy. The existing requirement that crypto 401 is denial therefore still requires suppressing challenge-driven authentication/replay and testing the emitted request count. Retry zero alone supplies no proof. This observation does not relax the original fixed-scope, bounded-budget or no-leak requirements or authorize additional provider capability.

Before dependency introduction, record the accepted boundary exception with both the original and correction normative digests. Include this approved correction in the owning story's context and approval notes without rewriting the original approval subject. Run affected API, dependency, regression, diagnostic and conformance checks from the original design. A restore pass supplies dependency evidence only; any new incompatible graph or implementation gap returns for disposition.

## Decision requested

Approve this exact correction for additive local Story 8.6 implementation, including the revised Azure.Core catalog addition in the Builds submodule and retention of the approved predecessor disposition. Approval must identify the human accurately and remains single-maintainer-attested unless separate reviewers actually participate. Until then, the adapter/catalog changes and acceptance claims remain pending.

<!-- HX-PP-AZURE-CORE-CORRECTION-END -->

## Evidence and limitations

Owning source HEAD: `b46fa93e2926c9be39096ae76e920d38d338db8d`; .NET SDK 10.0.403. The [owning story](story-azure-key-vault-production-adapter-conformance-plan.md) records the exact restore and authority commands and results. Disposable probe inputs/logs remain under `/tmp/story86-catalog-compat-yy973wev/`.

| Probe | Result |
|---|---|
| Unchanged central catalog with Aspire.Hosting.Azure.AppContainers 13.6.4 | Restore succeeds; Azure.Core resolves to 1.64.0 |
| Same project plus the two originally approved catalog additions | Restore fails NU1109; AppContainers requires Azure.Core >=1.62.0, conflicting with 1.54.0 |
| Corrected catalog with versionless Core, Identity, Keys and AppContainers references | Restore succeeds with Core 1.64.0, Identity 1.21.0 and Keys 4.10.2 |
| Control versus corrected probe resolved libraries | No library/version removed or replaced; only Keys 4.10.2 added |
| Approval subjects | All 11 identity checks pass; both independent golden tools pass V001–V003 |

This is an isolated compatibility graph, not a full solution restore, adapter test result, CI run or Azure conformance receipt.

API inspection used dotnet-inspect 0.26.0 against net10.0. `diff --package Azure.Core@1.54.0..1.64.0 --tfm net10.0 --breaking --json` reports two removed ConfigurationExtensions.WithAzureCredential overloads. `rg -n 'WithAzureCredential' src tests samples -g '*.cs'` found no use. The four-argument HttpPipelineBuilder.Build API has an exact match; member inspection confirms the public bearer-token constructors, HttpMessage.BufferResponse and abstract RequestContent disposal/length/write members. These checks cover the design's selected extension seams, not all SDK behavior.

The source review fetched [BearerTokenAuthenticationPolicy.cs](https://github.com/Azure/azure-sdk-for-net/blob/254a1b693af968afee40958e77d0762b44a1b13c/sdk/core/Azure.Core/src/Pipeline/BearerTokenAuthenticationPolicy.cs) and [HttpPipelineBuilder.cs](https://github.com/Azure/azure-sdk-for-net/blob/254a1b693af968afee40958e77d0762b44a1b13c/sdk/core/Azure.Core/src/Pipeline/HttpPipelineBuilder.cs) from the package-declared commit. Retained source SHA-256 values are respectively `136e4fbaf8d55d01dc5e53c6852b5a08822dff5a5034d47648c0fd4a6d76df18` and `8ffafbcdb30e1af57b76e3488c9ae51b1b38c131ac1f6af68a298f50ac1a2d0a`. Review confirmed the independent CAE challenge resend and builder hooks for explicit retry/diagnostic/custom-transport settings. Transport isolation, actual cancellation/clearing, hidden authentication work and no-leak behavior remain implementation/test obligations.

The normative digest covers the exact UTF-8 LF bytes after the begin marker line and before the end marker.

## Approval record

Approved on 2026-11-03 by Administrator, the interactive project owner, through the reply “approve” to the explicit request to approve this prepared correction and continue implementation. The approved normative SHA-256 is `360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e`. This is a single-maintainer-attested owner decision. It covers additive local Story 8.6 implementation, Core 1.64.0 and Keys 4.10.2 catalog additions in Builds, and retention of the original predecessor disposition. Original approval bytes and the owning frozen block remain unchanged. Azure authority, live qualification, production, release and successor gates remain separate.

### spec-8-6-identity-diagnostics-disposition.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-8-6-identity-diagnostics-disposition.md

# Story 8.6 Managed-Identity Diagnostic Disposition Candidate

The interactive user approved the exact normative digest below through the content-bound choice recorded in [the owner approval record](../../../../implementation-artifacts/story-8-6-identity-diagnostics-owner-approval.json). Delegated Codex implementation is authorized only within that exception. This single-maintainer-attested decision claims no independent review or Azure conformance.

<!-- HX-PP-IDENTITY-DIAGNOSTICS-BEGIN -->

## Exact diagnostic-policy change proposed

This candidate supplements section 6 of the approved [Azure SDK exception](../../../archive-v6/implementation/spec-8-6-crypto-boundary-amendment.md), normative SHA-256 `fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394`, together with the approved [Core pin correction](../../../archive-v6/implementation/spec-8-6-azure-core-pin-correction.md), normative SHA-256 `360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e`. Original approval bytes, engine authority, frozen intent and predecessor disposition remain unchanged. This candidate has no authority until the project owner approves its exact normative digest.

Permit one diagnostic-data exception: the exact configured **ManagedIdentityClientId** may be present in the pinned vendor's **Azure-Identity** EventSource payloads for **LogMsalAlways (event 24)** and **ManagedIdentityCredentialSelected (event 26)**. The exception applies only to that selected identifier in those named SDK events. It does not permit application/adapter logging of the raw identifier, or its appearance in other event types, exception output, HTTP instrumentation, activities, metrics or application logs.

This explicitly relaxes the original safe-fingerprints-only rule for those vendor diagnostic payloads. Hosts or exporters enabling these sources can observe the selected client identifier. It does not claim the SDK suppressed or redacted it. The current reproduction contains two matching event-24 emissions and one event-26 emission; that observed count is not a promise about every production acquisition.

## Preserved restrictions and acceptance

All public SDK content/logging/tracing/unsafe-identity switches remain disabled. Do not enable SDK diagnostics from the adapter, replace the SDK, change package pins, remove deterministic user-assigned identity support, add a credential chain, use reflection, patch vendor code, or manipulate global listeners to hide events.

Access tokens, identity-header secrets, provider/vault/key URIs, key names/versions, plaintext, DEKs and other protected values retain the original prohibitions across every required observer. All request-count, cancellation, foreground-token-refresh, buffer ownership/clearing, exact-version, remote-only, custody and conservative-reconciliation requirements remain in force.

Retain the native managed-identity subprocess sentinel and every existing test. Its updated expectation must identify the permitted event source/name/ID and exact selected-identifier category; it must reject that identifier in any other channel and still scan complete payloads for every prohibited canary. Keep the physical-request-count and typed-failure assertions. Do not skip or disable the test or broadly exempt Azure-Identity/MSAL events. Live observers must apply the same narrow policy, report only safe categories/counts/fingerprints, and avoid exporting captured raw messages. The separately supplied live authority must explicitly bind this approved diagnostic-policy digest.

After approval, record this supplemental digest in the owning story/context and boundary register before adjusting expectations. Rerun the adapter suite and affected guards; retain the observed vendor-emission evidence. SDK, event schema/source, credential profile or newly exposed identifier/channel changes require fresh disposition. This amendment grants no Azure environment, resource/network/identity/fault mutation, live-run, Server, 8.7, production, release or G5 authority.

## Owner decision requested

Approve this exact identifier-only vendor-diagnostic exception for continued local Story 8.6 implementation and validation. The decision must identify the human accurately and remains single-maintainer-attested unless separate reviewers actually participate. Declining or withholding this decision preserves the original rule and the failing sentinel; it does not authorize another workaround.

<!-- HX-PP-IDENTITY-DIAGNOSTICS-END -->

## Observed evidence

Source HEAD at this checkpoint is `692da20b403e9fc5e3bb101660cbaf5dab97862c`, reached through external history changes that the implementation agents preserved. The test/verification-note working-tree delta is recorded separately in the [owning story](story-azure-key-vault-production-adapter-conformance-plan.md).

With public diagnostic switches disabled, the real pinned managed-identity SDK, a fake user-assigned client ID and a loopback 503 endpoint emit three matching records: Azure-Identity.LogMsalAlways twice and ManagedIdentityCredentialSelected once. All matches contain the configured client-ID canary; none contains the identity-header canary. A parent-agent reproduction also attached first-chance exception observation and found the same three EventSource-only matches. This local probe made no Azure calls and demonstrates no access-token/header-secret/vault-URI/key-URI disclosure in the exercised path. It does not certify every SDK failure path.

The retained failing test is `AzureManagedIdentityRetryTests.V081_ManagedIdentityHasOnePhysicalRequestPerAcquisition`. The complete adapter run before the parent diagnostic cleanup was 138 total / 137 passed / one failed / zero skipped. The parent reproduced the failure independently; it remains required and has not been exempted.

The selected net10.0 graph is Azure.Core 1.64.0, Azure.Identity 1.21.0, Keys 4.10.2 and existing transitive Microsoft.Identity.Client 4.92.0. Identity's net10.0 facade forwards the inspected identity implementations to Core; the emitter source identity is `254a1b693af968afee40958e77d0762b44a1b13c`, with the package hashes already bound by the approved exception/correction. Local inspection retained `LogMsalAlways` calling `WriteEvent(24, message)` directly and `ManagedIdentityCredentialSelected` checking informational EventSource enablement before `WriteEvent(26, credentialType, id)`. Neither emitter checks a per-client diagnostic flag. No additional supported suppression was found in the inspected public surface.

Raw local observations, decompiled emitter snippets, 65-component dependency inventory and graphs remain under `/tmp/story86-dependencies/`; independent parent build/sentinel logs are `/tmp/story86-parent-build.log` and `/tmp/story86-parent-sentinel.log`. These are disposable local evidence, not CI or Azure receipts. Actual Azure conformance and final workflow review remain pending. No diagnostic allowance had been applied at that historical checkpoint; the exact later owner-approved supplement and its limitations are recorded below.

## Approval record

The interactive user in this Codex task answered **“Approve the exact client-ID exception (Recommended)”** to the exact digest-bound question retained in [the owner approval record](../../../../implementation-artifacts/story-8-6-identity-diagnostics-owner-approval.json). Its `recordedAtUtc` is recording time only; the response supplied no human-response timestamp. Codex implements under that delegation and claims no independent reviewers. Original normative marker bytes, prior approval bytes and frozen story intent remain unchanged. Historical failed observations above are retained as evidence; the approved exception supplies no live Azure, production, Server, release or G5 authority.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR37 in the approved v6 planning sources.
- R2 — NFR1 in the approved v6 planning sources.
- R4 — NFR3 in the approved v6 planning sources.
- R5 — NFR4 in the approved v6 planning sources.
- R11 — NFR17 in the approved v6 planning sources.
- R12 — NFR19 in the approved v6 planning sources.
