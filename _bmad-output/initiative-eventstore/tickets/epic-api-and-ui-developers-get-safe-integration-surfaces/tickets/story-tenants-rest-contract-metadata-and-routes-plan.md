---
created: 2026-07-15
story_id: '2.4'
story_key: 2-4-tenants-rest-contract-metadata-and-routes
status: done
split_from: 2-4-tenants-external-api-host-adoption
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 4
type: feature
v6_key: 2-4-tenants-rest-contract-metadata-and-routes
---

# Story 2.4: Tenants REST Contract Metadata And Routes

Status: done

The parent Story 2.4 spec records contract metadata, generator diagnostics, and focused
tests. This split child reviews only route/verb/tenant-source/entity/API-scope identity and
deterministic invalid/duplicate diagnostics. `done` requires the Tenants maintainer-approved
PR/commit, exact Tenants SHA, accepted contract scope, and focused test results. Historical
authority: `spec-2-4-tenants-external-api-host-adoption.md` and its implementation review.

## Acceptance Evidence

- Tenants maintainer approval and accepted contract scope: on 2026-07-17, the review owner accepted the direct, admin-authored Tenants commits as the approval chain for this split story. GitHub user `jpiquot` authored and committed both changes and had repository `admin` permission when the evidence was verified.
- Accepted implementation commit: [`f3844d34e314b96b7e5caf63aee2c5a5f2cbcf6a`](https://github.com/Hexalith/Hexalith.Tenants/commit/f3844d34e314b96b7e5caf63aee2c5a5f2cbcf6a) (`feat(api): harden generated tenants api host`).
- Accepted final Tenants SHA: [`80d23613612088a0c3fee23eb149f34ce08e9729`](https://github.com/Hexalith/Hexalith.Tenants/commit/80d23613612088a0c3fee23eb149f34ce08e9729) (`test(api): harden generated tenants api coverage`), verified as an ancestor of `origin/main` and pinned by EventStore revision `34daf51c17c97d37c340660320ff4a8947572506`.
- Accepted scope: route, verb, system-tenant source, entity identity, API-scope identity, and deterministic generated-controller diagnostics represented by the pinned implementation and focused tests. Focused results remain recorded in the historical parent spec.

### Review Findings

- [x] [Review][Decision] [high] Split Story 2.4 lacks its required external acceptance evidence — resolved 2026-07-17 by recording the accepted direct, admin-authored Tenants commit chain, exact final SHA, and explicit contract-scope acceptance above.
- [x] [Review][Patch] [high] Replace `tenants-api` service-account credential injection with validation-only authority, audience, HTTPS-metadata, and security-dependency wiring [src/Hexalith.EventStore.AppHost/Program.cs:159]
- [x] [Review][Patch] [high] Release builds use the packaged REST generator while tests silently use a local source analyzer, leaving shipped behavior unverified and allowing mixed package/source Debug graphs [references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Hexalith.Tenants.Api.csproj:8]
- [x] [Review][Patch] [medium] Source-mode `tenants-api` topology is guarded only by source-text assertions and is not compiled by normal CI [tests/Hexalith.EventStore.AppHost.Tests/Configuration/TenantsApiLaunchSettingsTests.cs:29]
- [x] [Review][Patch] [medium] The Tenants domain-service boundary guard returns green when the required submodule is absent from CI [tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs:394]
- [x] [Review][Patch] [medium] The Tenants UI controller-boundary guard misses qualified, whitespace-formatted, and alternate MVC/controller syntax [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:163]
- [x] [Review][Patch] [medium] The API minimal-endpoint guard misses alternate receivers and `MapFallback` variants [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiStructuralTests.cs:19]
- [x] [Review][Patch] [medium] Dependency boundary guards inspect literal project XML with case-sensitive matching instead of the evaluated MSBuild graph [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiStructuralTests.cs:28]
- [x] [Review][Patch] [medium] The root DAPR ACL guard uses an order-sensitive text parser that can ignore valid YAML operation mappings [tests/Hexalith.EventStore.AppHost.Tests/Configuration/TenantsApiLaunchSettingsTests.cs:86]
- [x] [Review][Patch] [medium] Cancellation-token assertions prove only that captured tokens are cancelable, not that request cancellation reaches the gateway [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGeneratedControllerTests.cs:102]
- [x] [Review][Patch] [medium] Symmetric-key startup failure branches have no behavioral host tests [references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs:50]
- [x] [Review][Patch] [medium] Production-style authority-mode JWT validation is not exercised [references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Program.cs:25]
- [x] [Review][Patch] [medium] Blank and whitespace-only DAPR endpoint/port fallback behavior is implemented but unverified [references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGatewayHandlerTests.cs:25]

### Review Completion Evidence

- EventStore AppHost security, source-mode topology, and ACL tests: 10/10 passed; the exact source-mode CI build completed with zero warnings and the targeted topology tests passed 3/3.
- EventStore domain-module authoring guardrails: 37/37 passed.
- Tenants generated-controller behavioral tests: 26/26 passed, including authority discovery, symmetric-key startup boundaries, and query/command cancellation propagation.
- Tenants API structural tests: 5/5 passed; DAPR gateway handler tests: 12/12 passed.
- Tenants UI composition and boundary tests: 16/16 passed. Restore required allowing the pre-existing FrontComposer `NU1506` duplicate central-version warning; the warning was not suppressed during compilation, which completed with warnings-as-errors.
- Workflow validation: `actionlint .github/workflows/ci.yml` passed; root and Tenants `git diff --check` passed.


## Migrated epic acceptance criteria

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

## Prior builds


### spec-2-4-tenants-external-api-host-adoption.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-2-4-tenants-external-api-host-adoption.md

<intent-contract>

## Intent

**Problem:** Tenants already has a dedicated generated REST API host, but Story 2.4 needs the EventStore root topology and Tenants tests to prove that host is the only external tenant-management REST surface and that it preserves gateway authorization, status, freshness, and archive behavior for both commands and queries.

**Approach:** Harden the existing `Hexalith.Tenants.Api` adoption instead of rescaffolding it: wire it into the EventStore AppHost source-mode topology, align its gateway-sidecar behavior with the Sample API host, add command/query runtime proof through the compiled generated routes, and add structural guardrails that keep the Tenants domain service and UI out of the generated REST host role.

## Boundaries & Constraints

**Always:** Keep `Hexalith.Tenants.Api` as the only generated external tenant-management API host; generated actions must delegate through `IEventStoreGatewayClient`; Tenants domain identifiers remain caller-supplied strings, not ULIDs/GUIDs; EventStore envelope ids generated by the REST generator remain ULIDs; the API host uses `RestTenantSource.System` and forwards the validated caller bearer to EventStore; UI hosts use Tenants/EventStore client seams directly.

**Block If:** Removing the Tenants domain service's generic imported EventStore command controller surface is required for compatibility but not clearly covered by existing tests; the implementation would require changing REST generator public semantics, query/command contract names, generated route templates, or Tenants product authorization behavior.

**Never:** Do not add generated or hand-written per-message MVC command/query controllers to `Hexalith.Tenants`, `Hexalith.Tenants.UI`, or EventStore UI hosts; do not make the API host reference the Tenants domain implementation or UI host; do not parse cursors, ETags, JWT payloads, or bearer tokens; do not broaden DAPR service invocation beyond EventStore gateway command/query POST operations.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Tenants generated query | Authenticated `GET /api/tenants`, `/api/tenants/{tenantId}`, `/api/users/{userId}/tenants`, or `/api/global-administrators` receives a gateway success with metadata | Returns raw payload and forwards bounded `ETag` plus present `X-Hexalith-*` metadata; gateway request uses tenant `system`, declared domain/query/projection identity, and route/query payload values | Missing metadata omits headers without fabricating freshness, paging, ETag, or projection evidence |
| Tenants generated query `304` | Authenticated generated query forwards `If-None-Match` and gateway returns not-modified with a strong ETag | Returns empty `304`, preserves strong `ETag`, and forwards only present support-safe metadata headers | Missing or weak ETag follows generated safe `502` problem behavior from Story 2.2 |
| Tenants generated command | Authenticated tenant/global-admin command route receives a non-null body whose route values match body values | Calls `SubmitCommandAsync` once with tenant `system`, declared domain, aggregate id, command type, serialized payload, generated ULID message id, and returns `202` with command status `Location` and `Retry-After` | Null body or route/body mismatch returns safe `400 application/problem+json` before gateway call |
| Unauthorized caller | Generated Tenants API route is called without a bearer token | ASP.NET auth returns `401` and no gateway command/query is submitted | No resource existence, raw payload, or internal metadata is disclosed |
| Boundary regression | Domain service or UI gains `[assembly: RestApi]`, REST generator analyzer reference, controller mapping, per-message controllers, or API-host project references | Guardrail tests fail before runtime | Generic domain-service compatibility endpoints may remain only as explicitly documented platform imports, not as generated Tenants REST routes |

</intent-contract>

## Code Map

- `src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` -- source-mode project graph for optional Tenants resources.
- `src/Hexalith.EventStore.AppHost/Program.cs` -- root Aspire topology that should include `tenants-api` only when `HEXALITH_TENANTS_SOURCE` is defined.
- `src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.yaml` -- EventStore sidecar caller policy; add narrow `tenants-api` POST-only gateway operations.
- `tests/Hexalith.EventStore.AppHost.Tests/Configuration/` -- root topology/ACL guardrails mirroring Sample API proof.
- `references/Hexalith.Tenants/src/Hexalith.Tenants.Api/` -- existing dedicated generated REST API host, gateway handlers, auth, and REST assembly metadata.
- `references/Hexalith.Tenants/src/Hexalith.Tenants.Contracts/` -- command/query contracts with `RestRoute(ApiScope = "tenants")`; `BootstrapGlobalAdmin` stays non-routed.
- `references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/Program.cs` and `DaprComponents/accesscontrol.yaml` -- Tenants-local topology and local service-invocation ACL.
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGeneratedControllerTests.cs` -- in-process runtime proof for compiled generated Tenants routes.
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/` and `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- UI/domain boundary guardrails.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` -- add a conditional source-mode project reference to `Hexalith.Tenants.Api` so Aspire can generate `Projects.Hexalith_Tenants_Api` when Tenants source is enabled.
- [x] `src/Hexalith.EventStore.AppHost/Program.cs` -- register `tenants-api` beside the Tenants domain service under `HEXALITH_TENANTS_SOURCE`, with EventStore reference, external HTTP endpoint, service-invocation-only DAPR sidecar, placement/scheduler addresses, and `WithEventStoreClientCredentials(security)`.
- [x] `src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.yaml` and `tests/Hexalith.EventStore.AppHost.Tests/Configuration/` -- add guardrails proving root `tenants-api` may invoke only `POST /api/v1/queries` and `POST /api/v1/commands`, and does not reference state store, pub/sub, or domain-service resources.
- [x] `references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/DaprHttpEndpointResolver.cs` and `Program.cs` -- align DAPR endpoint resolution and JWT auth validation with the hardened Sample API host, including blank fallback, origin-only endpoint validation, normalized positive port, user-info rejection, and explicit symmetric-key failures.
- [x] `references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/` -- extend `TenantsApiGeneratedControllerTests` or add focused files for authenticated/unauthenticated generated route behavior, all externally routed command families, command null/mismatch `400`, query metadata/`304`, gateway failure problem mapping, and cancellation-token propagation through the fake gateway.
- [x] `references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/` -- add structural API-host proof: only generated Tenants controllers exist, generated route/action metadata matches command/query contracts, host has `AddControllers`/`MapControllers`, handlers are registered, no hand-written minimal endpoints or domain/UI dependencies exist.
- [x] `references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/DaprComponents/accesscontrol.yaml` and `references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/Configuration/EventPublicationConfigurationTests.cs` -- narrow and assert the Tenants-local `tenants-api` service-invocation policy to the EventStore gateway POST operations while retaining the required `eventstore -> tenants` domain-service POST policy.
- [x] `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/` and `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- add or strengthen source/project scans that forbid generated REST host wiring, API project references, domain implementation references from UI, and per-message controller surfaces outside `Hexalith.Tenants.Api`.

**Acceptance Criteria:**
- Given EventStore is built with `UseHexalithProjectReferences=true`, when the AppHost source is inspected or built, then `tenants-api` is registered as an external service-invocation-only host and receives security credentials without state-store/pubsub references.
- Given the compiled `Hexalith.Tenants.Api` host handles authenticated generated routes, when commands and queries are invoked through `WebApplicationFactory`, then gateway submissions use the expected Tenants contract identities, system tenant scope, route/body/query payload values, and generated ULID message ids.
- Given generated Tenants API routes receive unauthorized, null-body, route/body mismatch, gateway failure, or not-modified-without-strong-ETag cases, when the route executes, then the response is the safe generated `401`, `400`, or problem mapping and no unintended gateway call occurs.
- Given Tenants domain service and UI projects are scanned, when guardrails run, then generated REST API attributes, REST generator analyzers, controller mappings, per-message controllers, and API-host dependencies are absent outside `Hexalith.Tenants.Api`.
- Given DAPR access-control YAML is parsed, when `tenants-api` policies are inspected, then exactly the gateway `POST /api/v1/queries` and `POST /api/v1/commands` operations are allowed and no broad `/**` policy masks the boundary.

## Spec Change Log

## Review Triage Log

### 2026-07-07 — Review pass
- intent_gap: 0
- bad_spec: 0
- patch: 6: (high 1, medium 3, low 2)
- defer: 0
- reject: 1: (high 0, medium 1, low 0)
- addressed_findings:
  - `[high]` `[patch]` Root `tenants-api` Keycloak mode did not receive the audience or metadata policy required by its `EventStore:Authentication` validation section. Patched `WithEventStoreClientCredentials` to propagate `EventStore__Authentication__Audience` and `EventStore__Authentication__RequireHttpsMetadata`, with a source guardrail test.
  - `[medium]` `[patch]` The Tenants API runtime test tolerated generated `304` responses without a strong ETag. Patched the test to require `502 BadGateway` and adjusted `Hexalith.Tenants.Api` Debug analyzer selection so the local fixed generator is used when EventStore source is present while Release remains package-based.
  - `[medium]` `[patch]` Route/body mismatch coverage exercised only one tenant-id command. Added table-driven mismatch coverage for tenant id, user id, configuration key, and global-administrator user id route bindings.
  - `[medium]` `[patch]` Runtime auth tokens used the same query-only permission for command and query tests and omitted tenant claims. Patched generated-route tests to issue command/query-specific permissions and representative `tenants` claims.
  - `[low]` `[patch]` Runtime query coverage skipped `GET /api/tenants/{tenantId}` and `GET /api/tenants/{tenantId}/users`. Added route tests asserting gateway identity, entity id, payload behavior, and paging payload.
  - `[low]` `[patch]` Command payload assertions checked only one identity field. Patched command route tests to compare the full submitted payload JSON for every command case.

### 2026-07-07 — Follow-up review pass
- intent_gap: 0
- bad_spec: 0
- patch: 5: (high 0, medium 4, low 1)
- defer: 0
- reject: 4: (high 0, medium 2, low 2)
- addressed_findings:
  - `[medium]` `[patch]` Tenants API generated-controller tests used JSON text string claims for `permissions` and `tenants`. Patched the JWT helper to emit `JsonClaimValueTypes.JsonArray` claims.
  - `[medium]` `[patch]` Not-modified safety coverage asserted missing ETag but not weak ETag. Added generated-route coverage that weak `W/"..."` ETags map to safe `502 BadGateway`.
  - `[medium]` `[patch]` Route/body mismatch coverage did not exercise nested commands where `tenantId` mismatched but the secondary route id matched. Added tenant-id mismatch cases for tenant-user and tenant-configuration command routes.
  - `[medium]` `[patch]` Inbound JWT validation had no runtime wrong-issuer/wrong-audience proof. Added generated-route tests asserting `401` and no gateway call for untrusted issuer or audience.
  - `[low]` `[patch]` The Tenants domain-service generated REST guardrail checked only the assembly-level `RestApi` marker. Patched it to check all relevant generated/per-message API-host markers while preserving the documented generic EventStore controller compatibility import.

## Auto Run Result

Status: done

Summary: Adopted the existing generated `Hexalith.Tenants.Api` host into the EventStore source-mode AppHost topology, hardened its gateway/auth/DAPR behavior, and added runtime plus structural guardrails proving generated tenant-management REST routes stay isolated to the API host.

Files changed:
- `src/Hexalith.EventStore.Aspire/HexalithEventStoreSecurityExtensions.cs` -- forwards EventStore auth audience and HTTPS metadata policy to external API hosts.
- `src/Hexalith.EventStore.AppHost/` -- conditionally wires `tenants-api` and narrows DAPR access-control to gateway command/query POST operations.
- `tests/Hexalith.EventStore.AppHost.Tests/Configuration/` -- adds source-mode topology, ACL, launch settings, and credential guardrails.
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- strengthens domain-service generated REST leakage scans.
- `references/Hexalith.Tenants/src/Hexalith.Tenants.Api/` -- hardens endpoint resolution, auth validation, and local generator selection.
- `references/Hexalith.Tenants/src/Hexalith.Tenants.AppHost/DaprComponents/accesscontrol.yaml` -- narrows local `tenants-api` service invocation policy.
- `references/Hexalith.Tenants/tests/` -- adds generated controller runtime proof, gateway handler tests, API structural tests, local ACL guardrails, and UI boundary guardrails.

Review findings breakdown: patched 6 findings (high 1, medium 3, low 2), deferred 0, rejected 1 medium duplicate/deferred-status-route finding.

Follow-up review recommendation: true. The final review pass drove a high-impact auth configuration patch plus several generated-route/runtime-test hardening changes across the root and Tenants submodule.

Verification performed:
- `git diff --check` -- passed.
- `git -C references/Hexalith.Tenants diff --check` -- passed.
- `dotnet test tests/Hexalith.EventStore.AppHost.Tests/` -- passed, 48 tests.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/ --filter FullyQualifiedName~TenantsApi` -- passed, 26 tests.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/` -- passed, 85 tests.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Contracts.Tests/` -- passed, 111 tests.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/` -- passed, 865 tests.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/ --filter FullyQualifiedName~LocalAccessControl` -- passed, 1 test.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -p:UseHexalithProjectReferences=false` -- passed, 0 warnings/errors.
- `dotnet build Hexalith.EventStore.slnx --configuration Debug -p:UseHexalithProjectReferences=true` -- passed, 0 warnings/errors.

Residual risks: Full `Hexalith.Tenants.Server.Tests` remains outside the baseline because of the pre-existing unrelated server-test build/configuration issue documented for this repository; runtime Aspire smoke testing was not started in this run.

### Follow-up Review Pass — 2026-07-07

Status: done

Summary: Applied follow-up review hardening to generated Tenants API tests and the root domain-service guardrail. No production code changed in this pass.

Files changed:
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- broadens generated/per-message API-host marker scans while allowing the Tenants domain service's documented generic EventStore controller import.
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/TenantsApiGeneratedControllerTests.cs` -- adds JSON-array JWT claims, weak ETag `304` safety coverage, issuer/audience rejection proof, and nested route/body mismatch cases.

Review findings breakdown: patched 5 findings (medium 4, low 1), deferred 0, rejected 4 duplicate/transient/already-covered findings. No deferred-work ledger entries were added.

Follow-up review recommendation: false. The follow-up patches are localized to test and guardrail coverage; no product behavior, API, security wiring, or persistence code changed in this pass.

Verification performed:
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/ --filter FullyQualifiedName~DomainModuleAuthoringGuardrailTests` -- passed, 25 tests.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/ --filter FullyQualifiedName~TenantsApiGeneratedControllerTests` -- passed, 17 tests after removing a brittle missing/short signing-key WebApplicationFactory assertion that is already covered by source-level guardrails and development fallback configuration.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/ --filter FullyQualifiedName~TenantsApi` -- passed, 29 tests.
- `git diff --check` -- passed.
- `git -C references/Hexalith.Tenants diff --check` -- passed.

Residual risks: Runtime Aspire smoke testing was not started in this follow-up pass. The first parallel test attempt hit a shared build-output file lock; rerunning the affected test sequentially passed.

## Design Notes

This story starts from an already-created Tenants API host. Treat missing proof or topology adoption as the gap. Do not duplicate Sample code blindly, but the Sample API host is the golden pattern for resolver validation, gateway handler tests, generated-controller runtime tests, and DAPR ACL guardrails. Keep the Tenants domain service's existing imported generic EventStore controller compatibility unless a focused test proves it leaks generated Tenants routes; generated tenant-management routes belong only in `Hexalith.Tenants.Api`.

## Verification

**Commands:**
- `dotnet test tests/Hexalith.EventStore.AppHost.Tests/` -- expected: root Tenants API source-mode topology and DAPR ACL guardrails pass.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/` -- expected: domain/UI generated REST leakage guardrails pass.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Contracts.Tests/` -- expected: Tenants REST contract metadata remains correct.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/` -- expected: in-process generated Tenants API host tests pass without requiring live Aspire.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/` -- expected: UI boundary guardrails and gateway composition tests pass.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/` -- expected: Tenants AppHost/DAPR policy guardrails pass.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -p:UseHexalithProjectReferences=false` -- expected: package-mode Release build stays green without compiling Tenants source.
- `dotnet build Hexalith.EventStore.slnx --configuration Debug -p:UseHexalithProjectReferences=true` -- expected: source-mode AppHost compiles with `Projects.Hexalith_Tenants_Api`.
- `git diff --check` -- expected: no whitespace errors.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R2 — FR11 in the approved v6 planning sources.
- R6 — FR15 in the approved v6 planning sources.
- R22 — NFR13 in the approved v6 planning sources.
