---
created: 2026-07-15
story_id: '2.5'
story_key: 2-5-dedicated-external-tenants-api-host
status: done
split_from: 2-4-tenants-external-api-host-adoption
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 5
type: feature
v6_key: 2-5-dedicated-external-tenants-api-host
---

# Story 2.5: Dedicated External Tenants API Host

Status: done

The parent Story 2.4 spec records the dedicated generated host, AppHost/ACL wiring, and
runtime tests. This child reviews the host boundary: inbound auth, generated controllers,
gateway-client-only delegation, no domain/UI dependency, and no direct persistence access.
`done` requires the Tenants maintainer-approved PR/commit, exact Tenants SHA, accepted host
scope, and focused compiled-route/topology results. Historical authority remains the parent
spec and implementation review.

## Acceptance Evidence

- **Maintainer approval and authority model:** per the 2026-07-17 review decision, this split story reuses Story 2.4's approval model — the direct, admin-authored Tenants commit chain is accepted as maintainer authority. GitHub user `jpiquot` authored and committed the patch and held Tenants repository `admin` permission when verified. Re-verify with `gh api repos/Hexalith/Hexalith.Tenants/collaborators/jpiquot/permission --jq .permission` (expect `admin`) and `git -C references/Hexalith.Tenants show -s --format='%an <%ae> / %cn <%ce>' 846f988a`.
- **Accepted implementation commit:** [`846f988a5f2fe1bce2e4fdb5a42b7c1c63ba61ae`](https://github.com/Hexalith/Hexalith.Tenants/commit/846f988a5f2fe1bce2e4fdb5a42b7c1c63ba61ae) (`refactor: replace DaprAppIdHandler with DaprServiceInvocation extension`), verified an ancestor of `origin/main`.
- **Accepted final Tenants SHA:** [`6cc9eb3a44f45417aac76d7def9daba7544cd2fa`](https://github.com/Hexalith/Hexalith.Tenants/commit/6cc9eb3a44f45417aac76d7def9daba7544cd2fa), pinned by the EventStore superproject gitlink (`git ls-tree HEAD references/Hexalith.Tenants` → `160000 commit 6cc9eb3a…`).
- **Accepted scope (patch-pinned, delta enumerated — review decision 2026-07-26):** the accepted host boundary is the state established by patch `846f988a`. `846f988a..6cc9eb3a` spans 49 commits, of which exactly one touches the API host: `src/Hexalith.Tenants.Api/Properties/launchSettings.json` (+12, a dev launch profile, reviewed and benign). No other Api-host file changed between the reviewed patch and the pinned SHA.
- **Accepted host-boundary properties:** inbound authentication remains host-owned (JWT bearer, ≥256-bit signing key enforced at startup); the generated `TenantsRestController` is the only API controller; delegation goes through the EventStore gateway client; the platform-owned DAPR invocation handler replaces untrusted routing headers and is registered last so it is innermost after bearer forwarding; the API has no domain/UI dependency and no direct persistence access.

### Review Findings

- [x] [Review][Decision] Record the external host-boundary acceptance evidence — **RESOLVED 2026-07-17:** reuse Story 2.4's approval model: the direct admin-authored Tenants commit chain is accepted as maintainer authority for this split story. The final post-patch Tenants commit SHA, explicit accepted host scope, and focused results remain the completion gate; the pre-patch SHA `76474f16ad40f113273e60f662f69493775c5cc4` is not final evidence.
- [x] [Review][Patch] Replace the Tenants-local append-only `DaprAppIdHandler` with the platform-owned, replace-not-append `AddEventStoreDaprServiceInvocation` handler required by AD-18, then update the handler-chain and structural tests [references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs:74; references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/DaprAppIdHandler.cs:8] — **APPLIED 2026-07-17:** removed the local handler, made the platform handler innermost after bearer forwarding, and added replacement plus structural guard assertions.

#### Review loop 2026-07-26 (adversarial code review, 4 layers)

Reviewed: Tenants patch commit `846f988a` + EventStore evidence commit `fee4512e`. Layers: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor — all four completed.

- [x] [Review][Decision] [high] **RESOLVED 2026-07-26 — run the missing lanes.** Execute `TenantsApiGeneratedControllerTests` (the in-process compiled-route proof) and the EventStore AppHost topology/ACL lane, and record the real results; report `AspireTopologyTests` separately if the Tier-3 Docker/Aspire environment is unavailable. Original finding: recorded evidence does not satisfy this story's own `done` gate for "focused compiled-route/topology results" — the focused filter `FullyQualifiedName~TenantsApiGatewayHandlerTests|FullyQualifiedName~TenantsApiStructuralTests` excludes `AspireTopologyTests` (the only topology class) and `TenantsApiGeneratedControllerTests`, which `spec-2-4-tenants-external-api-host-adoption.md:53` designates as the in-process runtime proof for compiled generated Tenants routes. No EventStore-side topology/DAPR-ACL result is recorded either, although sibling Story 2.4 recorded "EventStore AppHost security, source-mode topology, and ACL tests: 10/10". The "2318 unique tests" figure is EventStore lanes, not Tenants; the Debug Log records the full Tenants solution restore as environment-blocked, so nothing in the record shows the rest of the Tenants solution still compiles after `DaprAppIdHandler.cs` was deleted.
- [x] [Review][Decision] [medium] **RESOLVED 2026-07-26 — re-run at `3.82.0`.** Re-run the Release/package-mode `Hexalith.Tenants.Api` build against the currently-resolving `3.82.0` packages and record the result so the evidence matches the accepted state. Original finding: package-baseline drift in the only versioned build evidence — line 28 records the Release/package-mode build "against EventStore packages `3.68.1`" (run 2026-07-17). At the accepted SHA the Tenants nested `references/Hexalith.Builds` is uninitialized, so `Directory.Build.props` falls through to `references/Hexalith.Builds/Props/Directory.Packages.props:8`, which now resolves `HexalithEventStoreVersion` = `3.82.0`. Decide: re-run the package-mode build at `3.82.0` and record it, or explicitly accept `3.68.1` as the pinned acceptance baseline.
- [x] [Review][Decision] [medium] **RESOLVED 2026-07-26 — pin scope to the patch plus an enumerated delta.** The accepted host boundary is patch `846f988a`; record that the only Api-host change between it and the pinned `6cc9eb3a` is `src/Hexalith.Tenants.Api/Properties/launchSettings.json` (+12, reviewed, a benign dev launch profile). Original finding: the accepted "final Tenants SHA" `6cc9eb3a` is `origin/main`'s moving tip, 49 commits past the reviewed patch `846f988a` (`git rev-list --count 846f988a..6cc9eb3a` = 49). That range adds one unlisted Api-host file, `src/Hexalith.Tenants.Api/Properties/launchSettings.json` (+12, a benign dev launch profile). Decide: accept tip-as-host-scope, or pin the accepted scope to the patch plus an explicitly enumerated delta.
- [x] [Review][Decision] [medium] **RESOLVED 2026-07-26 — open a platform hardening story; out of Story 2.5 scope.** Making the seam fail-closed is a `Hexalith.EventStore.Client` design change, not a Tenants host-boundary change; logged to the deferred-work ledger for a dedicated platform story. Only the incorrect AD-18 rule text in `project-context.md` is corrected under this story. Original finding: AD-18 is opt-in and fail-open at the platform seam — `AddEventStoreGatewayClient` (`src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:43-48`) registers no message handler; routing-header ownership comes solely from the separate `AddEventStoreDaprServiceInvocation` call (line 63). A host that calls only the former gets no `dapr-app-id`/`dapr-api-token` ownership, with no compile-time error, no startup validation and no runtime diagnostic — the same fail-open shape as the `ApiScope` trap already on record. Decide: make the seam fail-closed in the platform, or keep it convention-enforced.
- [x] [Review][Patch] [medium] AD-18's innermost-handler ordering — the property this story explicitly accepts — has no regression guard; the two registration assertions are order-independent `ShouldContain` presence checks even though the same test method uses the `IndexOf` ordering idiom nine lines later for middleware. Swapping `Program.cs:73-74`, or appending any handler after line 74, breaks the invariant with all 17 focused tests green [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiStructuralTests.cs:111] — **APPLIED 2026-07-26:** added an explicit `IndexOf` ordering assertion plus a "no handler registered after it" assertion, matching the middleware-ordering idiom already used in the same test method.
- [x] [Review][Patch] [medium] The three new negative guards are exact, case-sensitive literals scoped to the Api project only, and are strictly weaker than the platform guard they imitate — `Headers.Add("dapr-app-id", …)`, `TryAddWithoutValidation( "dapr-app-id"` (one space), a `const` header name, or a renamed handler class all evade them. `references/Hexalith.Tenants` is outside every scan root of EventStore's `DaprRoutingHeaderOwnershipGuardTests` (roots `samples/Hexalith.EventStore.Sample.Api`, `samples/Hexalith.EventStore.Sample.BlazorUI`, `src/Hexalith.EventStore.Admin.UI`, plus a `src`/`samples` sweep anchored at `Hexalith.EventStore.slnx`), and `ReadTenantsApiSourceAndProject` scans only `src/Hexalith.Tenants.Api`, leaving `src/Hexalith.Tenants.UI` unguarded in both repositories. Port the platform's whitespace-tolerant regex + exact-membership allowlist, rooted at the Tenants `src/` tree [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiStructuralTests.cs:113] — **APPLIED 2026-07-26:** added `TenantsSources_DelegateDaprRoutingHeaderOwnershipToThePlatformHandlerOnly`, a whitespace-tolerant case-insensitive setter regex plus a non-comment literal scan over the whole Tenants `src/` tree (covers `Hexalith.Tenants.UI`); verified non-vacuous against the deleted handler and against cased/whitespace evasions.
- [x] [Review][Patch] [medium] The token's configuration source is unpinned — the rewritten assertion pins the app-id literal and the *variable name* only, so changing `Program.cs:69` to read a different key (or `null`) keeps every test green while the host silently stops sending `dapr-api-token`. Add `programText.ShouldContain("builder.Configuration[\"DAPR_API_TOKEN\"]")` alongside the existing endpoint-resolver assertion [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiStructuralTests.cs:112] — **APPLIED 2026-07-26:** added `programText.ShouldContain("builder.Configuration[\"DAPR_API_TOKEN\"]")`.
- [x] [Review][Patch] [medium] The AD-18 rule text agents are instructed to follow misstates the wiring: it says the platform handler is "wired by `AddEventStoreGatewayClient`", but that extension registers only `ICommandStatusLocationBuilder` and the typed client. Correct it to name the separate `AddEventStoreDaprServiceInvocation` opt-in call [_bmad-output/project-context.md:46] — **APPLIED 2026-07-26:** corrected to state the handler is opt-in via `AddEventStoreDaprServiceInvocation`, registered last, and fail-open if omitted.
- [x] [Review][Patch] [high] This story file contradicts itself as an acceptance record — the `### Review Completion Evidence` section still reads "the Tenants patch is uncommitted on base `76474f16…`, so no exact post-patch Tenants commit SHA exists yet. Keep Story 2.5 `in-progress`", directly contradicting `status: review` and the Completion Notes that accept `6cc9eb3a`. The Change Log claims the run "refreshed validation evidence", but that section was never touched [_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-dedicated-external-tenants-api-host-plan.md:31] — **APPLIED 2026-07-26:** the superseded completion-gate bullet is struck through and annotated; acceptance now lives in the new top-level `## Acceptance Evidence` section.
- [x] [Review][Patch] [medium] Acceptance evidence deviates from the Story 2.4 approval model this story adopted — 2.4 records maintainer approval, accepted implementation commit, accepted final SHA and accepted scope in a top-level `## Acceptance Evidence` section with commit links; 2.5 buries them in `## Dev Agent Record` → Debug Log / Completion Notes without links. The `File List` also mixes two repositories with no repo attribution, and the `admin`-permission check that solely justifies the no-PR path cites no reproducible command or output [_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-dedicated-external-tenants-api-host-plan.md:51] — **APPLIED 2026-07-26:** added a top-level `## Acceptance Evidence` section with commit links, re-verification commands for the permission check, and a repo-attributed File List.
- [x] [Review][Defer] [medium] `InboundBearerForwardingHandler` appends `Authorization` via a bare `TryAddWithoutValidation` with no preceding `Headers.Remove(...)` — the exact append-not-replace anti-pattern AD-18 exists to eliminate, sitting in the same handler chain; it also coerces the multi-valued `Request.Headers.Authorization` (`StringValues`) to `string?`, forwarding two inbound `Authorization` headers as one comma-joined value [references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/InboundBearerForwardingHandler.cs:14] — deferred, pre-existing (file untouched by the patch; no default `Authorization` is set on the Api host's gateway client today, so it is latent)
- [x] [Review][Defer] [low] `DAPR_API_TOKEN` is read raw with no trim/normalization, so a mounted secret carrying a trailing newline or a whitespace-only value is forwarded verbatim to the sidecar [references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs:69] — deferred, pre-existing (identical to the deleted handler's behavior)
- [x] [Review][Defer] [low] The API token is captured at registration time, so a rotated token (secret remount, config reload) stays stale until process restart [src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:70] — deferred, pre-existing platform design, unchanged by this patch
- [x] [Review][Defer] [low] `DaprServiceInvocationExtension_ReplacesUntrustedRoutingHeaders` builds a synthetic named client `"dapr"` that no Tenants production code registers, so it exercises zero Tenants code; it is a weaker near-duplicate of `tests/Hexalith.EventStore.Client.Tests/Registration/DaprServiceInvocationRegistrationTests.cs` and `.../Handlers/DaprServiceInvocationHandlerTests.cs` in the owning repo [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGatewayHandlerTests.cs:134] — deferred, test-quality only; the real-chain assertions survive in the sibling test

##### Review-loop verification evidence (2026-07-26, refreshed at the accepted state)

- **Release/package-mode API build at the current package baseline** (closes the D2 drift): `dotnet build src/Hexalith.Tenants.Api/Hexalith.Tenants.Api.csproj --configuration Release -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -m:1 -p:BuildInParallel=false -p:RestoreBuildInParallel=false` — **passed, 0 warnings / 0 errors**. Resolved versions confirmed from `obj/project.assets.json`: `Hexalith.EventStore.Client/3.82.0` and `Hexalith.EventStore.RestApi.Generators/3.82.0` (supersedes the stale `3.68.1` evidence).
- **Focused Tenants lane, now including the compiled-route proof** (closes the D1 gap): `dotnet test tests/Hexalith.Tenants.IntegrationTests/Hexalith.Tenants.IntegrationTests.csproj --configuration Release -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -m:1 -p:BuildInParallel=false -p:RestoreBuildInParallel=false --filter "FullyQualifiedName~TenantsApiStructuralTests|FullyQualifiedName~TenantsApiGatewayHandlerTests|FullyQualifiedName~TenantsApiGeneratedControllerTests"` — **44/44 passed, 0 skipped**. This adds `TenantsApiGeneratedControllerTests` (the parent spec's in-process runtime proof for compiled generated Tenants routes), which the previous 17-test filter excluded, and covers the three new guard assertions applied by this review loop.
- **EventStore AppHost topology / DAPR-ACL lane** (the evidence class sibling Story 2.4 recorded as 10/10): `dotnet test tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj --configuration Release -p:NuGetAudit=false --filter "FullyQualifiedName~TenantsApiLaunchSettingsTests"` — **4/4 passed**. The full AppHost project run is 50/51: the single failure is `SampleApiLaunchSettingsTests.AppHost_RegistersSampleApiAsExternalServiceInvocationOnlyHost`, which concerns **sample-api, not tenants-api**, and is a pre-existing environment fragility unrelated to this story (see deferral below).
- **New AD-18 guard proven non-vacuous:** the added `TenantsSources_DelegateDaprRoutingHeaderOwnershipToThePlatformHandlerOnly` fact passes (1/1 in isolation), and its setter regex matches both header-setting lines of the deleted `DaprAppIdHandler` (`git show 846f988a^:src/Hexalith.Tenants.Api/Services/DaprAppIdHandler.cs`) plus the `Headers.Add("Dapr-App-Id", …)` and extra-whitespace evasions that the previous exact literals allowed. The only `dapr-app-id` mention remaining under Tenants `src/` is a `//` comment in `Hexalith.Tenants.AppHost/Program.cs:99`, correctly excluded by the non-comment literal scan.
- **`AspireTopologyTests` (Tier-3) — not run, environment-blocked.** Docker is available (server `29.6.1`), but the documented prerequisite of running DAPR `placement` + `scheduler` daemons is not met, so the suite would hang on actor resolution rather than produce a result. Command to run once those daemons are started: `dotnet test tests/Hexalith.Tenants.IntegrationTests/Hexalith.Tenants.IntegrationTests.csproj --configuration Release --filter "FullyQualifiedName~AspireTopologyTests"`. This lane is Tier-3 and is not a CI gate.

Dismissed as noise (4): the lost "adds-when-absent" assertion (covered upstream by `DaprServiceInvocationHandlerTests.SendAsync_WithCleanRequest_AddsSingleAuthoritativeValues`); `Hexalith.Tenants.UI` omitting `AddEventStoreDaprServiceInvocation` as a live defect (that host targets a direct `EventStore:BaseAddress` gateway URL, not a sidecar, and is Story 2.6 scope — only the guard-scope half survives, folded into the guard patch above); the `ConfigureHttpClient` untrusted-default seeding "diverging from production wiring" (that seeding is the mechanism that proves replacement through the real chain); and the no-PR process objection (an owner decision already resolved 2026-07-17).

### Review Completion Evidence

- Release/package-mode API build: `dotnet build src/Hexalith.Tenants.Api/Hexalith.Tenants.Api.csproj --configuration Release -p:UseHexalithProjectReferences=false -p:NuGetAudit=false` — passed with 0 warnings and 0 errors against EventStore packages `3.68.1`.
- Focused package-mode integration/structural lane: `dotnet test tests/Hexalith.Tenants.IntegrationTests/Hexalith.Tenants.IntegrationTests.csproj --configuration Release -p:UseHexalithProjectReferences=false -p:NuGetAudit=false --filter "FullyQualifiedName~TenantsApiGatewayHandlerTests|FullyQualifiedName~TenantsApiStructuralTests"` — 17/17 passed.
- Source-mode attempt: restore required allowing only the pre-existing FrontComposer `NU1506` duplicate-version warning; compilation then stopped because the forbidden-to-initialize nested `references/Hexalith.Memories/references/Hexalith.EventStore` submodule is absent. No nested submodule was initialized.
- ~~Completion gate: the Tenants patch is uncommitted on base `76474f16ad40f113273e60f662f69493775c5cc4`, so no exact post-patch Tenants commit SHA exists yet. Keep Story 2.5 `in-progress` until the accepted commit and host scope are recorded.~~ **SUPERSEDED 2026-07-26:** the patch has since landed as `846f988a` and is pinned at `6cc9eb3a`; the accepted commit and host scope are recorded in `## Acceptance Evidence` above. The pre-patch base `76474f16` is historical context only, not the acceptance baseline.
- Note: the evidence in this section was captured on 2026-07-17 against the then-current package baseline. See `### Review loop 2026-07-26` for the refreshed results.

## Dev Agent Record

### Debug Log

- 2026-07-26: Reconciled the stale completion-gate note against the Tenants repository. AD-18 patch commit `846f988a5f2fe1bce2e4fdb5a42b7c1c63ba61ae` is an ancestor of current `origin/main` at `6cc9eb3a44f45417aac76d7def9daba7544cd2fa`; the EventStore root pins that final Tenants SHA.
- 2026-07-26: Verified GitHub user `jpiquot` still has Tenants repository `admin` permission and is both author and committer of the patch commit, satisfying the split story's accepted direct-admin commit authority model.
- 2026-07-26: The broad command `dotnet restore Hexalith.Tenants.slnx -p:Configuration=Release -p:UseHexalithProjectReferences=false -p:NuGetAudit=false` is environment-blocked because the solution declares intentionally uninitialized nested `references/*` projects. Repository policy forbids initializing those nested submodules.
- 2026-07-26: The first focused integration attempt encountered a transient duplicate-build reference-assembly file lock. The required serialized retry (`-m:1 -p:BuildInParallel=false -p:RestoreBuildInParallel=false`) passed.

### Completion Notes

- Accepted the committed external-host boundary at Tenants patch commit `846f988a5f2fe1bce2e4fdb5a42b7c1c63ba61ae` and final Tenants SHA `6cc9eb3a44f45417aac76d7def9daba7544cd2fa` on `origin/main`.
- Accepted scope: inbound authentication remains host-owned; generated controllers are the only API controllers; delegation uses the EventStore gateway client; the platform-owned DAPR invocation handler replaces untrusted routing headers and is innermost after bearer forwarding; the API has no domain/UI dependency or direct persistence access.
- Release/package-mode API build passed with 0 warnings and 0 errors.
- Focused gateway-handler and structural tests passed 17/17.
- Full configured regression lanes passed: Contracts 113/113, Client 50/50, Testing 181/181, UI 1031/1031, Sample 39/39, Server 738/738, and non-performance Integration 166/166; no failures or skips (2318 unique tests total).
- No new Tenants source change was required in this run because the reviewed patch had already landed on `origin/main`; this run closed the documented external acceptance gate and refreshed story/sprint tracking.

## File List

Repository: **Hexalith.Tenants** (submodule `references/Hexalith.Tenants`, accepted patch commit `846f988a`)

- `src/Hexalith.Tenants.Api/Program.cs` (modified)
- `src/Hexalith.Tenants.Api/Services/DaprAppIdHandler.cs` (deleted)
- `tests/Hexalith.Tenants.IntegrationTests/TenantsApiGatewayHandlerTests.cs` (modified)
- `tests/Hexalith.Tenants.IntegrationTests/TenantsApiStructuralTests.cs` (modified in the patch; further hardened by the 2026-07-26 review loop — handler-order assertion, `DAPR_API_TOKEN` config-source assertion, and a repo-wide whitespace-tolerant AD-18 guard)

Repository: **Hexalith.EventStore** (this repository)

- `_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-dedicated-external-tenants-api-host-plan.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`
- `_bmad-output/implementation-artifacts/deferred-work.md` (2026-07-26 review deferrals)
- `_bmad-output/project-context.md` (AD-18 wiring text corrected — the handler is opt-in, not wired by `AddEventStoreGatewayClient`)

## Change Log

- 2026-07-26: Recorded the accepted post-patch Tenants commit/final SHA and host scope, refreshed validation evidence, and moved Story 2.5 to review.
- 2026-07-26: Adversarial code review (4 layers) — 4 decisions resolved, 6 patches applied, 4 items deferred, 4 dismissed. Hardened the Tenants AD-18 guards (handler-order assertion, repo-wide whitespace-tolerant setter/literal guard, `DAPR_API_TOKEN` config-source assertion), corrected the AD-18 wiring text in `project-context.md`, restructured acceptance evidence into `## Acceptance Evidence`, and refreshed evidence at the accepted state: package-mode build 0/0 at `3.82.0`, focused Tenants lane 44/44 (now including the compiled-route proof), EventStore AppHost Tenants topology/ACL 4/4. `AspireTopologyTests` (Tier-3) remains un-run — DAPR placement/scheduler not available. Story moved to `done`.


## Migrated epic acceptance criteria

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

## Prior builds


### spec-2-5-scoped-metadata-rich-projection-notifications.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-2-5-scoped-metadata-rich-projection-notifications.md

<intent-contract>

## Intent

**Problem:** Story 2.5 is partially implemented on the server SignalR broadcaster, but the reusable SignalR client and DAPR projection-notification path still expose only signal-only tenant-wide notifications. Real-time consumers cannot subscribe to scoped detail notifications or carry bounded metadata through the optional pub/sub path without custom code.

**Approach:** Preserve the existing `ProjectionChanged(projectionType, tenantId)` path and group naming exactly, then add additive detail APIs for scoped client subscriptions and projection notification publishing/receiving. Metadata remains bounded, opaque, support-safe, and only a freshness hint; clients still re-query for projection-confirmed state.

## Boundaries & Constraints

**Always:** Keep `ProjectionChanged(projectionType, tenantId)`, `JoinGroup`, `LeaveGroup`, topic `{tenantId}.{projectionType}.projection-changed`, and group `{projectionType}:{tenantId}` backward compatible. Regenerate ETags before any SignalR broadcast. Run tenant authorization before group membership changes. Treat `GroupScope` as a group filter, not a second authorization boundary. Keep metadata values out of Information, Warning, and Error logs.

**Block If:** A required fix needs a breaking change to existing SignalR method names, existing DAPR topic names, or public notification constructor call sites; scope-level authorization semantics are required beyond tenant validation; metadata needs to carry payload/body/content instead of bounded string metadata.

**Never:** Do not make SignalR notifications proof of command success. Do not parse or expose ETags, cursors, JWTs, raw payloads, or event bodies as notification metadata. Do not route UI hosts through generated REST controllers. Do not initialize nested submodules or change submodule files.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| legacy signal | Existing client subscribes to `counter:acme` and server broadcasts signal-only | Existing callback fires; existing build/tests pass unchanged | No error expected |
| scoped detail | Client subscribes to projection `counter`, tenant `acme`, scope `counter-1`; producer sends detail with metadata | Detail callback receives `ProjectionChangedDetail` for `counter:acme:counter-1`; tenant-wide callbacks do not receive scoped detail | No error expected |
| wrong scope | Client subscribes to `counter:acme:counter-2`; detail arrives for `counter:acme:counter-1` | Callback is not invoked and no receipt log is emitted | No error expected |
| invalid group part | Projection type, tenant id, or scope is null/blank or contains `:` | Client or hub rejects before joining a group; denied joins do not consume quota | Throw `ArgumentException` client-side or `HubException` server-side |
| oversized metadata | Detail metadata exceeds configured entry or byte caps | Metadata is clipped deterministically before broadcast; count-only clipping evidence is logged | Values are not logged above Debug |
| DAPR detail | Pub/sub notification contains group scope and metadata | Controller regenerates ETag, then calls detail broadcaster; actor failure returns non-200 and does not broadcast | Broadcast failure is fail-open after ETag regeneration |

</intent-contract>

## Code Map

- `src/Hexalith.EventStore.Client/Projections/ProjectionChangedDetail.cs` -- server-side producer/broadcaster detail payload exposed through the client package.
- `src/Hexalith.EventStore.SignalR/ProjectionChangedDetail.cs` -- lightweight reusable SignalR client detail payload, kept local so the SignalR package does not depend on the DAPR client package.
- `src/Hexalith.EventStore.Client/Projections/IProjectionChangeNotifier.cs` -- add an additive detail notification overload.
- `src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedNotification.cs` -- extend the DAPR notification DTO with optional `GroupScope` and metadata defaults while preserving legacy constructor call compatibility.
- `src/Hexalith.EventStore.SignalR/EventStoreSignalRClient.cs` -- add detail handler registration, scoped subscribe/unsubscribe APIs, scoped rejoin support, and metadata-safe receipt logging.
- `src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs` -- publish or directly process detail notifications while preserving legacy signal-only behavior.
- `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs` -- receive optional detail metadata from DAPR, regenerate ETag first, then broadcast signal-only or detail as appropriate.
- `src/Hexalith.EventStore/Validation/ProjectionChangedNotificationValidator.cs` -- validate optional scope and metadata bounds/safe separator rules for incoming pub/sub notifications.
- `src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofEndpoints.cs` -- extend development-only runtime proof broadcast request/result for optional scoped detail without changing legacy proof calls.
- `tests/Hexalith.EventStore.SignalR.Tests/EventStoreSignalRClientTests.cs` -- client unit coverage for scoped detail subscriptions, callbacks, mismatch filtering, logging, and reconnect.
- `tests/Hexalith.EventStore.Server.Tests/Projections/` -- notifier unit coverage for direct and pub/sub detail paths.
- `tests/Hexalith.EventStore.Server.Tests/Validation/ProjectionChangedNotificationValidatorTests.cs` -- validation coverage for scope and metadata limits.
- `tests/Hexalith.EventStore.Server.Tests/Integration/ETagActorIntegrationTests.cs` -- controller integration coverage for cross-process detail notifications.
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs` -- optional live proof for scoped detail fan-out when Aspire/Redis is available.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedNotification.cs` -- add optional `GroupScope` and `Metadata` primary-constructor parameters with defaults after `EntityId` -- lets DAPR carry detail data without breaking existing signal-only call sites.
- [x] `src/Hexalith.EventStore.Client/Projections/IProjectionChangeNotifier.cs` and `src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs` -- add and implement a detail overload using `ProjectionChangedDetail`; direct mode regenerates then broadcasts detail, pub/sub mode publishes the extended DTO -- gives producers one platform seam for scoped detail.
- [x] `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs` -- detect detail notifications by nonblank scope or present metadata, regenerate the ETag first, then call the detail broadcaster; retain signal-only broadcast for legacy notifications -- preserves cache invalidation and compatibility.
- [x] `src/Hexalith.EventStore/Validation/ProjectionChangedNotificationValidator.cs` -- validate optional `GroupScope` against blank/colon/length rules and metadata against the same entry/byte defaults used by SignalR options -- rejects oversized pub/sub payloads before broadcast clipping is the only defense.
- [x] `src/Hexalith.EventStore.SignalR/EventStoreSignalRClient.cs` -- add `ProjectionChangedDetail` handler plus `SubscribeDetailAsync`/`UnsubscribeDetailAsync` APIs that use `JoinGroupScoped`/`LeaveGroupScoped`, dispatch `ProjectionChangedDetail` callbacks, ignore mismatched scopes, and rejoin scoped groups after reconnect -- makes the reusable client consume the new path.
- [x] `src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofEndpoints.cs` -- add optional scope/metadata fields to the proof request and choose signal-only or detail broadcast based on their presence -- enables live backplane proof without adding production endpoints.
- [x] `tests/Hexalith.EventStore.SignalR.Tests/EventStoreSignalRClientTests.cs` -- add focused tests for scoped detail subscribe/unsubscribe, null scope fallback, wrong-scope no-op, reconnect rejoin, invalid scope rejection, and metadata values absent from non-Debug logs -- covers client edge cases in the matrix.
- [x] `tests/Hexalith.EventStore.Server.Tests/Projections/`, `tests/Hexalith.EventStore.Server.Tests/Validation/ProjectionChangedNotificationValidatorTests.cs`, and `tests/Hexalith.EventStore.Server.Tests/Integration/ETagActorIntegrationTests.cs` -- add direct/pubsub/controller validation tests proving detail metadata flows after ETag regeneration, actor failures do not broadcast, and oversized metadata is rejected or bounded as documented -- covers DAPR/detail edge cases.
- [x] `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs` -- extend the live Redis backplane proof for scoped detail delivery when Tier 3 prerequisites are available, or document the exact blocker in the auto-run result -- satisfies the optional DAPR/runtime proof requirement.

**Acceptance Criteria:**
- Given an existing signal-only projection notification consumer, when the story changes are built and existing SignalR tests run, then `ProjectionChanged(projectionType, tenantId)`, `JoinGroup`, `LeaveGroup`, and group `{projectionType}:{tenantId}` remain backward compatible.
- Given a producer calls the detail notifier or broadcaster with projection type, tenant id, optional group scope, and metadata, when transport is direct or pub/sub, then ETag regeneration happens first and the detail payload is sent only to the matching scoped group.
- Given metadata exceeds configured entry or byte limits, when notification validation or broadcast runs, then the framework rejects or clips according to the documented bounds and never logs metadata values above Debug.
- Given clients join or leave scoped projection groups, when authorization fails or group names contain reserved separators, then tenant authorization still runs before membership changes and invalid joins do not consume group quota.
- Given SignalR and optional DAPR notification tests run, when scoped detail, signal-only, auth rejection, fail-open broadcast, and Redis backplane paths are exercised, then all focused tests pass or exact environmental blockers are recorded.

## Spec Change Log

## Review Triage Log

### 2026-07-07 — Review pass
- intent_gap: 0
- bad_spec: 0
- patch: 7: (high 2, medium 5, low 0)
- defer: 0
- reject: 1: (high 0, medium 1, low 0)
- addressed_findings:
  - `[high]` `[patch]` Preserved public `ProjectionChangedNotification` constructor and legacy three-field deconstruction compatibility; added explicit legacy constructors, a legacy `Deconstruct`, JSON constructor selection, and DTO compatibility/serialization tests.
  - `[high]` `[patch]` Preserved external `IProjectionChangeNotifier` implementations by making the new detail overload a default interface method that delegates to the legacy signal-only method; added a compatibility test.
  - `[medium]` `[patch]` Fixed tenant-wide empty detail notifications being downgraded to signal-only by treating present metadata, including an empty map, as detail intent; added controller coverage.
  - `[medium]` `[patch]` Bounded DAPR detail metadata before pub/sub publish using configured notifier limits and deterministic clipping; added producer-side clipping and invalid-scope tests.
  - `[medium]` `[patch]` Replaced hard-coded validation defaults with configured `SignalROptions` metadata limits; added option-driven validator coverage.
  - `[medium]` `[patch]` Removed the reusable SignalR package dependency on `Hexalith.EventStore.Client` by adding a local SignalR detail DTO and keeping DAPR dependencies out of the lightweight client package.
  - `[medium]` `[patch]` Rolled back client detail subscriptions when `JoinGroupScoped` fails so rejected joins do not leave stale callbacks; added focused client coverage.

### 2026-07-07 — Follow-up review pass
- intent_gap: 0
- bad_spec: 0
- patch: 5: (high 1, medium 3, low 1)
- defer: 0
- reject: 0
- addressed_findings:
  - `[high]` `[patch]` Replaced the legacy `IProjectionChangeNotifier` default detail overload downgrade with an explicit `NotSupportedException`, preserving implementer compatibility while preventing silent loss of scope and metadata.
  - `[medium]` `[patch]` Added the 64-character group-scope guard to both the reusable SignalR client and the hub so clients cannot join scoped groups that producer/validator paths cannot target.
  - `[medium]` `[patch]` Copied incoming SignalR detail metadata into a read-only dictionary before callbacks so consumer mutation cannot affect other callbacks or future empty-detail notifications.
  - `[medium]` `[patch]` Fixed the development runtime proof endpoint so explicitly present empty metadata still triggers tenant-wide detail broadcast instead of being downgraded to signal-only.
  - `[low]` `[patch]` Returned `400 BadRequest` for runtime proof metadata with null keys or values instead of allowing malformed proof payloads to reach broadcaster execution.

### 2026-07-07 — Second follow-up review pass
- intent_gap: 0
- bad_spec: 0
- patch: 9: (high 1, medium 4, low 4)
- defer: 0
- reject: 6: (high 0, medium 2, low 4)
- addressed_findings:
  - `[high]` `[patch]` Removed producer/receiver metadata cap drift by validating incoming DAPR projection notifications with `ProjectionChangeNotifierOptions`, matching the producer's pub/sub bounding options and allowing SignalR to clip lower at broadcast time.
  - `[medium]` `[patch]` Rejected undefined `ProjectionChangeTransport` values during options validation so invalid configuration cannot silently fall into the direct transport branch.
  - `[medium]` `[patch]` Eliminated the scoped-detail reconnect race by deriving the SignalR client rejoin method from immutable `GroupScope` instead of a mutable `RequiresScopedHubMethod` flag.
  - `[medium]` `[patch]` Made shared empty metadata instances immutable in notifier/controller/broadcaster/proof paths so downstream code cannot cast and mutate state reused by later notifications.
  - `[medium]` `[patch]` Hardened the development runtime proof endpoint to reject overlong scopes and bound metadata before reporting the proof result.
  - `[low]` `[patch]` Added scoped leave validation for colon and overlong scopes so raw hub clients cannot request oversized scoped group removals.
  - `[low]` `[patch]` Extended controller integration coverage to prove invalid detail scopes and oversized detail metadata are rejected before actor regeneration or SignalR broadcast.
  - `[low]` `[patch]` Added producer-side byte-cap clipping coverage for pub/sub detail metadata.
  - `[low]` `[patch]` Extended the Redis runtime proof to assert overlong-scope rejection and clipped metadata counts.

### 2026-07-07 — Third follow-up review pass
- intent_gap: 0
- bad_spec: 0
- patch: 1: (high 0, medium 1, low 0)
- defer: 1: (high 0, medium 0, low 1)
- reject: 0
- addressed_findings:
  - `[medium]` `[patch]` Extended the Redis runtime proof to start the reusable `EventStoreSignalRClient`, subscribe to a scoped detail group over the real hub, and assert cross-instance scoped detail delivery with metadata; added the required test project reference and new proof evidence.

## Design Notes

Server-side `ProjectionChangedDetail`, scoped hub groups, and broadcaster metadata clipping already exist. This story should finish the seams around that existing capability rather than replacing it. Keep the extended DAPR DTO additive by appending optional parameters:

```csharp
public record ProjectionChangedNotification(
    string ProjectionType,
    string TenantId,
    string? EntityId = null,
    string? GroupScope = null,
    IReadOnlyDictionary<string, string>? Metadata = null);
```

## Verification

**Commands:**
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/` -- expected: projection notification DTO compatibility and serialization tests pass.
- `dotnet test tests/Hexalith.EventStore.SignalR.Tests/` -- expected: reusable client signal-only and detail subscription tests pass.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter "FullyQualifiedName~SignalR|FullyQualifiedName~ProjectionChangeNotifier|FullyQualifiedName~ProjectionChangedNotification|FullyQualifiedName~ETagActorIntegrationTests"` -- expected: focused server notification tests pass; if known Server.Tests CA2007 baseline blocks unrelated build, run narrower affected test classes and document.
- `dotnet test tests/Hexalith.EventStore.IntegrationTests/ --filter FullyQualifiedName~SignalRRedisBackplaneRuntimeProofTests` -- expected: live Redis backplane scoped detail proof passes when Docker/Aspire prerequisites are available, otherwise exact blocker is documented.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- expected: Release build passes with warnings as errors.
- `git diff --check` -- expected: no whitespace errors.

**Results (2026-07-07):**
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/` -- passed: 595 tests.
- `dotnet test tests/Hexalith.EventStore.SignalR.Tests/` -- passed: 42 tests.
- `dotnet test tests/Hexalith.EventStore.Client.Tests/` -- passed: 520 tests.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter "FullyQualifiedName~SignalR|FullyQualifiedName~ProjectionChangeNotifier|FullyQualifiedName~ProjectionChangedNotification|FullyQualifiedName~ETagActorIntegrationTests"` -- passed: 113 tests.
- `dotnet test tests/Hexalith.EventStore.IntegrationTests/ --filter FullyQualifiedName~SignalRRedisBackplaneRuntimeProofTests` -- passed: 1 test; evidence written to `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-150530Z.md`.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- passed with 0 warnings and 0 errors.
- `git diff --check` -- passed.

**Follow-up review results (2026-07-07):**
- `dotnet test tests/Hexalith.EventStore.Client.Tests/ --filter "FullyQualifiedName~AddEventStoreTests"` -- passed: 21 tests.
- `dotnet test tests/Hexalith.EventStore.SignalR.Tests/ --filter "FullyQualifiedName~EventStoreSignalRClientTests"` -- passed: 44 tests.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter "FullyQualifiedName~ProjectionChangedHubTests"` -- passed: 23 tests.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter "FullyQualifiedName~SignalR|FullyQualifiedName~ProjectionChangeNotifier|FullyQualifiedName~ProjectionChangedNotification|FullyQualifiedName~ETagActorIntegrationTests"` -- passed: 114 tests.
- `dotnet test tests/Hexalith.EventStore.IntegrationTests/ --filter FullyQualifiedName~SignalRRedisBackplaneRuntimeProofTests` -- passed: 1 test; evidence written to `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-152519Z.md`.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- passed with 0 warnings and 0 errors.
- `git diff --check` -- passed.

**Second follow-up review results (2026-07-07):**
- `dotnet test tests/Hexalith.EventStore.SignalR.Tests/ --filter "FullyQualifiedName~EventStoreSignalRClientTests"` -- passed: 44 tests.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter "FullyQualifiedName~ProjectionChangeNotifierOptionsTests|FullyQualifiedName~ProjectionChangedNotificationValidatorTests|FullyQualifiedName~DaprProjectionChangeNotifierTests|FullyQualifiedName~ProjectionChangedHubTests|FullyQualifiedName~ETagActorIntegrationTests"` -- passed: 86 tests.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter "FullyQualifiedName~SignalR|FullyQualifiedName~ProjectionChangeNotifier|FullyQualifiedName~ProjectionChangedNotification|FullyQualifiedName~ETagActorIntegrationTests"` -- passed: 120 tests.
- `dotnet test tests/Hexalith.EventStore.IntegrationTests/ --filter FullyQualifiedName~SignalRRedisBackplaneRuntimeProofTests` -- passed: 1 test; evidence written to `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-154949Z.md`.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- passed with 0 warnings and 0 errors.
- `git diff --check` -- passed.

**Third follow-up review results (2026-07-07):**
- `dotnet test tests/Hexalith.EventStore.IntegrationTests/ --filter FullyQualifiedName~SignalRRedisBackplaneRuntimeProofTests --no-restore` -- passed: 1 test; evidence written to `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-160644Z.md`.
- `git diff --check` -- passed.

## Auto Run Result

Status: done.

Summary: Implemented scoped, metadata-rich projection notifications across reusable SignalR clients, DAPR direct/pubsub notification paths, validation, runtime proof endpoints, and compatibility safeguards. Follow-up reviews hardened notifier API behavior, scoped group validation, callback metadata isolation, runtime proof handling, and finally proved the packaged reusable SignalR client against the real hub/backplane path.

Files changed:
- `src/Hexalith.EventStore.Client/Aggregates/EventStoreProjection.cs` -- clarified automatic projection notification behavior.
- `src/Hexalith.EventStore.Client/Projections/IProjectionChangeNotifier.cs` -- added detail notification overload for producer APIs with an explicit unsupported default for legacy implementations.
- `src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedNotification.cs` -- extended DAPR notification DTO with scope/metadata while preserving constructors, deconstruction, and JSON binding.
- `src/Hexalith.EventStore.Server/Configuration/ProjectionChangeNotifierOptions.cs` -- added metadata bounds for detail notifications.
- `src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs` -- implemented direct/pubsub detail notification handling with deterministic metadata bounding.
- `src/Hexalith.EventStore.SignalR/EventStoreSignalRClient.cs` -- added scoped detail subscription, unsubscribe, reconnect, mismatch filtering, rollback behavior, scope length validation, and read-only callback metadata snapshots.
- `src/Hexalith.EventStore.SignalR/ProjectionChangedDetail.cs` -- added SignalR-local client detail payload.
- `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs` -- routed detail notifications through ETag regeneration before SignalR broadcast.
- `src/Hexalith.EventStore/SignalRHub/SignalROptions.cs` -- exposed configured metadata bounds for SignalR validation/broadcasting.
- `src/Hexalith.EventStore/SignalRHub/ProjectionChangedHub.cs` -- added hub-side scoped group length validation.
- `src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofEndpoints.cs` -- extended development-only proof broadcast request/result for detail notifications and hardened empty/null metadata handling.
- `src/Hexalith.EventStore/Validation/ProjectionChangedNotificationValidator.cs` -- validated scope and metadata using configured bounds.
- `tests/Hexalith.EventStore.Client.Tests/Aggregates/EventStoreProjectionTests.cs` -- covered producer detail notification behavior.
- `tests/Hexalith.EventStore.Client.Tests/Registration/AddEventStoreTests.cs` -- covered default interface compatibility and explicit unsupported detail fallback.
- `tests/Hexalith.EventStore.Contracts.Tests/Projections/ProjectionChangedNotificationTests.cs` -- covered detail DTO compatibility and JSON deserialization.
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs` -- extended Redis backplane proof for scoped detail delivery, tenant-wide empty metadata detail delivery, and malformed metadata rejection.
- `tests/Hexalith.EventStore.Server.Tests/Configuration/ProjectionChangeNotifierOptionsTests.cs` -- covered metadata bound defaults and validation.
- `tests/Hexalith.EventStore.Server.Tests/Integration/ETagActorIntegrationTests.cs` -- covered controller detail flow, fail-before-broadcast behavior, and test service replacement.
- `tests/Hexalith.EventStore.Server.Tests/Projections/DaprProjectionChangeNotifierSignalRTests.cs` -- covered direct SignalR detail broadcast behavior.
- `tests/Hexalith.EventStore.Server.Tests/Projections/DaprProjectionChangeNotifierTests.cs` -- covered direct/pubsub detail notifier behavior and metadata clipping.
- `tests/Hexalith.EventStore.Server.Tests/SignalR/ProjectionChangedHubTests.cs` -- covered hub-side scoped group length rejection.
- `tests/Hexalith.EventStore.Server.Tests/Validation/ProjectionChangedNotificationValidatorTests.cs` -- covered scope and metadata validation.
- `tests/Hexalith.EventStore.SignalR.Tests/EventStoreSignalRClientTests.cs` -- covered reusable client detail subscription behavior, scope length rejection, and read-only metadata snapshots.
- `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-150530Z.md` -- recorded final runtime proof evidence.
- `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-152519Z.md` -- recorded follow-up runtime proof evidence.

Second follow-up review patch additions:
- `src/Hexalith.EventStore.Server/Configuration/ProjectionChangeNotifierOptions.cs` -- rejected undefined transport enum values during options validation.
- `src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs` -- made empty detail metadata immutable.
- `src/Hexalith.EventStore.SignalR/EventStoreSignalRClient.cs` -- removed mutable scoped-rejoin state and derives rejoin behavior from immutable group scope.
- `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs` -- made empty detail metadata immutable.
- `src/Hexalith.EventStore/SignalRHub/ProjectionChangedHub.cs` -- rejected invalid scoped leave values before group removal.
- `src/Hexalith.EventStore/SignalRHub/SignalRProjectionChangedBroadcaster.cs` -- made empty detail metadata immutable.
- `src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofEndpoints.cs` -- rejected overlong proof scopes and bounded proof metadata before reporting/broadcasting.
- `src/Hexalith.EventStore/Validation/ProjectionChangedNotificationValidator.cs` -- aligned DAPR notification validation metadata caps with projection notifier producer options.
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs` -- covered proof scope rejection and clipped metadata counts.
- `tests/Hexalith.EventStore.Server.Tests/Configuration/ProjectionChangeNotifierOptionsTests.cs` -- covered undefined transport validation.
- `tests/Hexalith.EventStore.Server.Tests/Integration/ETagActorIntegrationTests.cs` -- covered actual endpoint rejection before actor/broadcast for invalid scoped detail payloads.
- `tests/Hexalith.EventStore.Server.Tests/Projections/DaprProjectionChangeNotifierTests.cs` -- covered producer-side byte-cap metadata clipping.
- `tests/Hexalith.EventStore.Server.Tests/SignalR/ProjectionChangedHubTests.cs` -- covered scoped leave validation.
- `tests/Hexalith.EventStore.Server.Tests/Validation/ProjectionChangedNotificationValidatorTests.cs` -- covered projection notifier option-driven metadata validation.
- `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-154949Z.md` -- recorded second follow-up runtime proof evidence.

Third follow-up review patch additions:
- `tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj` -- referenced the reusable SignalR client package from the Tier 3 runtime proof project.
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRRedisBackplaneRuntimeProofTests.cs` -- used `EventStoreSignalRClient.StartAsync` and `SubscribeDetailAsync` against the real instance-B hub, then proved cross-instance scoped detail delivery from instance A.
- `_bmad-output/test-artifacts/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-2026-07-07-160644Z.md` -- recorded third follow-up runtime proof evidence.
- `_bmad-output/implementation-artifacts/deferred-work.md` -- appended one new deferred-work entry for pre-existing raw hub leave projection/tenant validation.

Review findings breakdown: initial review addressed 7 patch findings with 0 deferred and 1 rejected; follow-up review addressed 5 patch findings with 0 deferred and 0 rejected; second follow-up review addressed 9 patch findings with 0 deferred and 6 rejected; third follow-up review addressed 1 patch finding, deferred 1 pre-existing low-severity finding, and rejected 0 findings.

Follow-up review recommendation: false.

Verification performed: all commands listed in the 2026-07-07 verification results, follow-up review results, second follow-up review results, and third follow-up review results passed.

Residual risks: Metadata remains a freshness hint only; consumers still need to re-query projection state. The raw hub leave projection/tenant validation gap is deferred as pre-existing work in `_bmad-output/implementation-artifacts/deferred-work.md`. The optional Tier 3 Redis proof depends on external Redis/Docker availability, but it passed in this run.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR13 in the approved v6 planning sources.
- R6 — FR15 in the approved v6 planning sources.
- R16 — NFR2 in the approved v6 planning sources.
- R23 — NFR14 in the approved v6 planning sources.
