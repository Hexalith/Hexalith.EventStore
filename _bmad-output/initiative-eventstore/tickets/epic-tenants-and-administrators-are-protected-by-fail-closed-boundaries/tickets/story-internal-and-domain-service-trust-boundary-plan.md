---
title: 'Story 5.5: Internal And Domain-Service Trust Boundary'
type: feature
created: '2026-09-22'
status: done
baseline_commit: 253980f9eb63cc5a7d96be7c8676197e78f39d67
baseline_revision: c1faa0bf14cf189b24453d50611c8613e58be545
resume_commit: 69b244d9cfb0e5fc077e324fe9c2a9cae7d026dc
workflow_checkpoint: step-05-done
review: quick
review_source: pinned
lenses_ran: [quick]
route: full
route_source: auto
risk: medium
review_loop_iteration: 3
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-5-context.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/epics.md'
ticket: 5
v6_key: 5-5-internal-and-domain-service-trust-boundary
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** A plaintext DAPR caller header creates a global-administrator principal. Domain routes and projection notifications lack credentials, while Tenants trusts wire administrator flags.

**Traces:** R5, R8, R9.

**Approach:** Authenticate the application channel and independently establish the caller identity; authorize each operation and scope before binding or downstream work. Rebuild administrator context from trusted identity at every protected boundary and preserve the three anonymous probes.

**Decision:** Use `APP_API_TOKEN` to authenticate the DAPR-to-app channel and short-lived workload assertions from the existing trusted JWT issuer for caller, audience, and operation proof. Reuse the shared JWT validation contract; do not introduce a custom signing protocol or certificate platform. Human administrator authority requires separately verified, current delegation or authorization.

**Approved follow-up (QM-1):** Use the existing Direct projection notification transport. Withdraw the projection notification PubSub path until a separately approved delivery contract supplies independently verified broker-topic information. Do not remove the enum value, route signature, or published DTOs. Existing PubSub configuration must fail startup with a clear migration action rather than silently changing delivery semantics. Authenticated calls to the retired callback get a bounded non-retryable refusal before binding or effects. This decision does not change domain-event pub/sub or the approved SignalR Redis backplane.

## Boundaries & Constraints

**Always:** Deny missing, duplicate, conflicting, expired, wrong-audience, wrong-caller, wrong-operation, and unavailable credentials before protected work. Canonicalize the public tenant for Direct notifications and deny retired PubSub delivery before effects. Keep only `/health`, `/alive`, and `/ready` explicitly anonymous and support-safe. Retain authorized internal and delegated-human flows and bounded, safe reason/correlation telemetry.

**Never:** Derive grants from `dapr-caller-app-id`, loopback, ACLs, mTLS alone, or wire admin flags. Commit secrets; weaken public Admin policy or DTOs; claim Stories 5.6–5.8 topology parity; or change Story 5.10 reserved-`system` provisioning.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Internal invocation | Valid workload, audience, operation, tenant | Minimal principal; permitted operation executes | Wrong/stale proof denies |
| Header forgery | App ID or admin flag without proof | No grant or downstream work | Bounded denial |
| Route override | SDK or pre-mapped `/project` | Same policy on effective endpoint | Weak override fails inventory/startup |
| Direct projection notification | Valid public tenant, including mixed case that canonicalizes to the same tenant | ETag changes for the canonical tenant and bounded broadcast occurs | Invalid or reserved tenant has no effects |
| Retired projection PubSub | PubSub configured, or delivery arrives at the legacy callback | Startup refuses PubSub or authenticated callback returns 404 before binding | Zero actor, broker publish, freshness, and SignalR effects |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore/Authentication/DaprInternalAuthenticationHandler.cs`, `DaprInternalAuthenticationOptions.cs`, `Extensions/ServiceCollectionExtensions.cs` — header-only admin mint. Reuse fixed-time channel-token verification from `Operations/Security/DaprAppChannelTokenMiddleware.cs`.
- `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs`, `EventStoreDomainEventsEndpointExtensions.cs` — unsecured routes and overrides. `ServiceDefaults/Extensions.cs` marks probes anonymous.
- `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs`, `src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs` — body-driven ETag/broadcast and topic-producing publisher; bind publisher/topic/tenant first.
- `src/Hexalith.EventStore.Server/DomainServices/DaprDomainServiceInvoker.cs`, `src/Hexalith.EventStore/Queries/DaprDomainQueryInvoker.cs` — outbound proof; query invoker forwards bearer.
- `src/Hexalith.EventStore.Server/Commands/SubmitCommandExtensions.cs`, `src/Hexalith.EventStore.Contracts/Queries/QueryEnvelope.cs`, gateway controllers, `references/Hexalith.Tenants/src/Hexalith.Tenants.Server/` — wire flags reach active Tenants decisions; replace their authority with verified context in the owning repositories.
- `tests/Hexalith.EventStore.DomainService.Tests/EventStoreDomainServiceExtensionsTests.cs`, `tests/Hexalith.EventStore.Server.Tests/Authentication/DaprInternalAuthenticationHandlerTests.cs`, `tests/Hexalith.EventStore.Server.Tests/Integration/ETagActorIntegrationTests.cs` — route, credential, and callback suites currently accept unsecured positives.
- `src/Hexalith.EventStore.Client/Effects/HttpTrustedEffectSubmitter.cs`, `src/Hexalith.EventStore.DomainService/ReminderCoordinator.cs`, `src/Hexalith.EventStore/Controllers/TrustedEffectsController.cs`, `docs/guides/typed-reminders.md` — domain services submit trusted effects to `api/v1/trusted-effects` through Dapr. They are internal callers too and need their own workload assertion.
- `references/Hexalith.Tenants/src/Hexalith.Tenants/Bootstrap/TenantBootstrapHostedService.cs`, `src/Hexalith.EventStore.AppHost/Program.cs` (`ConfigureLocalTokenIssuer`) — the global-administrator bootstrap relied on the `tenants` app-id allow-list. Keycloak mode has a delegated admin grant; symmetric mode, which the Tier-3 `AspireContractTestFixture` uses, has none.
- `src/Hexalith.EventStore/Program.cs`, `tests/Hexalith.EventStore.IntegrationTests/Helpers/DaprInvocationReadinessProbe.cs` — gateway default authorization; the Tier-3 readiness probe invokes `admin/operational-index-metadata`.

## Tasks & Acceptance

### Approved Direct-only follow-up

The existing AppHost was started in isolated mode on the baseline, the EventStore resource became healthy, and the owned AppHost was stopped before the edits. Implement only this follow-up, not the historical deferred findings.

- [x] `src/Hexalith.EventStore.Server/Configuration/ValidateProjectionChangeNotifierOptions.cs` and `Projections/DaprProjectionChangeNotifier.cs` — refuse PubSub at host startup irrespective of signing mode or custom issuer. Protect both public notifier overloads independently of host validation so an injected options value cannot publish. Preserve Direct validation, actor and scoped SignalR behavior, public enum/options, and constructor compatibility. Remove dead publication internals or make withdrawal clear in code. Clarify the generic issuer capability comment in `src/Hexalith.EventStore.ServiceDefaults/Authentication/IWorkloadAssertionIssuer.cs`.
- [x] `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs` and `ProjectionNotificationTopicAttribute.cs` / `Extensions/ProjectionNotificationEndpointExtensions.cs` — retain the exact public controller action path, signature, and sidecar policy. A narrow MVC resource filter (or equivalent endpoint mechanism that preserves action identity) returns 404 before binding for authorized stale deliveries. The action itself has no mutation path. Remove only projection notification topic advertisement, leaving other Dapr subscriptions and actor callbacks intact.
- [x] `src/Hexalith.EventStore.Gateway/Routing/DevelopmentDaprCallbackReceiver.cs`, `deploy/dapr/subscription-projection-changed.yaml`, `module/hexalith.module-manifest.v2.json`, and the deploy/configuration/security guides — recognize the retired action without trusting replacement metadata or widening the catalog; do not advertise the retired subscription. Document migration to Direct, removal of stale subscription resources, continued Redis backplane availability, and that Dapr projection-notification distribution is not supported. Preserve unrelated domain-event components and app health.
- [x] `tests/Hexalith.EventStore.Server.Tests` projection options, notifier, callback, and catalog classes — replace assertions that require the withdrawn transport with startup/outbound refusal, no subscription advertisement, authorized pre-binding callback refusal, no ETag or broadcast change, and valid Direct notifications. Keep unrelated boundary cases and prove Direct effects. Do not add a test-only PubSub bypass.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/NativeActorCatalogLiveTests.cs` and any Tier-3 `SignalRDapr*ProofTests` and evidence fixture actually affected — retain independent actor/catalog/SignalR assertions that are still valid. Rework coverage that depends on successful PubSub notification into explicit retirement or supported Direct coverage. Do not skip required tests, or represent historical experimental PubSub distribution proofs as current support. Report exact tests not runnable and why.

Risk is medium because a deployment that opted in to PubSub must change configuration and retire the stale subscription before upgrading. No package release, Git mutation, or deployment is part of this implementation. Preserve the published surfaces and call out the change of behavior for maintainers.

#### Direct-only review corrections

- [x] `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` and `tests/Hexalith.EventStore.Server.Tests/Configuration/ProjectionChangeNotifierOptionsTests.cs` — register the built-in validator alongside host validators. Prove a host registering a successful additional validator before `AddEventStoreServer` still refuses `PubSub` at startup with the Direct migration message, while Direct still starts.
- [x] `src/Hexalith.EventStore/Extensions/ProjectionNotificationEndpointExtensions.cs`, `tests/Hexalith.EventStore.ProviderVerification/ProviderVerificationHost.cs`, `tests/Hexalith.EventStore.Server.Tests/Controllers/ProjectionSubscriptionMetadataTests.cs`, and `docs/guides/upgrade-path.md` — make the exact retired action's pre-CloudEvents guard available to supported package composition. Preserve the action, route and mapping signatures, the shared channel-policy authorization order, and the fail-closed MVC fallback. Prove that the documented host setup returns an empty 404 without entering CloudEvents for an authorized stale callback, does not weaken unauthenticated denial, and leaves domain-event middleware active. Verify public accessibility from a consumer without friend access and keep the older published-package build path compatible.
- [x] `module/hexalith.module-manifest.v2.json` — remove the retired projection `PubSubName` runtime binding as well as the already-removed subscription. Verify the retained domain-event runtime binding and integration topics are unchanged.
- [x] `tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionRuntimeProofTests.cs` and its Dapr fixture — restore the independently valid shared state-store outage and readback assertions without projection PubSub. During both a TCP reset and a silent blackhole, verify bounded Dapr read failure from both sidecars, then verify the same persisted version and ETag on both after recovery. Keep the existing stale broker refusal and SignalR rejoin and tenant checks. Preserve independent persisted readback after a replica restart.
- [x] `## Verification` — run the affected focused suites on the revised source, then attempt the candidate Release gate. Record exact commands and counts, distinguishing the old-package smoke check from candidate package evidence. Keep `in-review` until checks for the exact candidate and maintainer PR approval or merge are recorded.

**Execution:**
- [x] `src/Hexalith.EventStore.ServiceDefaults/`, `src/Hexalith.EventStore/Authentication/`, `src/Hexalith.EventStore/Extensions/ServiceCollectionExtensions.cs` — add shared credential validation, startup checks, and operation policy; remove header-only admin mint.
- [x] `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs` and `EventStoreDomainEventsEndpointExtensions.cs` — protect every SDK operational, subscription, and effective host-override route; retain only the three anonymous probes.
- [x] `src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs` and `src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs` — bind authenticated publisher, topic, and tenant before freshness or SignalR effects.
- [x] `src/Hexalith.EventStore.Server/Commands/SubmitCommandExtensions.cs`, `src/Hexalith.EventStore.Contracts/Queries/QueryEnvelope.cs`, `references/Hexalith.Tenants/src/Hexalith.Tenants.Server/Aggregates/TenantAggregate.cs`, `references/Hexalith.Tenants/src/Hexalith.Tenants/Queries/Handlers/TenantQueryHandlerBase.cs` — replace wire-admin authority with verified delegation; retain authorized behavior.
- [x] `src/Hexalith.EventStore.AppHost/Program.cs` and the three test files in Code Map — wire runtime secrets and prove real-pipeline zero-effect denials, valid flows, and route inventory; extend Tenants tests at their owning paths.
- [x] `src/Hexalith.EventStore.DomainService/`, `src/Hexalith.EventStore.Client/Effects/HttpTrustedEffectSubmitter.cs`, AppHost and realm — a domain service's trusted-effect submission carries its own assertion (caller = its Dapr app id, audience `eventstore`, operation `eventstore:trusted-effect`) from the shared issuer. Provision a workload credential for each submitting domain service, allow-list it in EventStore `Authentication:DaprInternal:AllowedCallers`, and update `typed-reminders.md`.
- [x] `src/Hexalith.EventStore.ServiceDefaults/Authentication/` issuer and realm — in authority mode, request and cache one token per (audience, operation) through authority scopes (Keycloak optional client scopes). Check the returned `aud` and `eventstore:operation` before attaching it, and grant no audience or operation by default.
- [x] `references/Hexalith.Tenants/src/Hexalith.Tenants/Bootstrap/TenantBootstrapHostedService.cs` and AppHost — bootstrap the global administrator with a delegated human credential in both AppHost modes (symmetric: a locally signed, short-lived token for `Tenants:BootstrapGlobalAdminUserId`), and document the production bootstrap credential.
- [x] Hardening, each verified in the real pipeline:
  - The gateway default policy authenticates only `JwtBearer`.
  - The inventory requires the sidecar-channel policy on `dapr/subscribe`, subscription and actor routes, and counts a fallback only if it denies anonymous.
  - An administrator-verifier failure returns a bounded 503 with reason and correlation, with no raw exception text.
  - EventStore fails startup in authority mode without `Authentication:WorkloadIssuer` client credentials.
  - A discovered token endpoint is cached only after validation.
  - `DaprInvocationReadinessProbe` targets an anonymous probe route or presents a valid assertion.
- [x] Tests:
  - The principal is rebuilt minimal for assertions carrying `sub`, `global_admin`, roles and tenant claims.
  - A real publisher→receiver round trip runs for both notifier overloads.
  - Pub/sub notifier tests pass an issuer.
  - `DaprAppChannelToken.Verify` returns `Unconfigured` outside Development.
  - Publish-mode workload-client wiring is asserted (secret parameter), and so is the `sample` JWT contract.
  - Two verifiers, one allowing and one denying, remove the flag.
  - `ProjectionChangedNotification.ToString` redacts the provenance.
  - A Keycloak-shaped token works: multi-value `aud`, operations as an array.
- [x] Docs — external IdP constraints: token lifetime within the receiver's `MaximumLifetimeSeconds`, service-account-only workload clients, one audience scope per domain service. Symmetric mode lets every key holder mint any assertion and is Development/break-glass only. Administrator authority comes from the global-administrators read model and so is eventually consistent. Domain modules keep the Dapr app-health path on an anonymous probe.

**Acceptance Criteria:**
- Given forged headers or admin flags, when a protected route runs, then no grants or downstream effects occur.
- Given valid scoped workload or human delegation, when an allowed route runs, then only its authorized operation/tenant executes with attribution.
- Given all domain-service routes and overrides, when metadata is enumerated, then non-probes require credentials and only three probes are anonymous.
- Given absent, wrong, stale, duplicate, or topic-mismatched callback proof, when delivered, then ETag and SignalR do not run.
- Given verifier failure, when a protected request arrives, then bounded denial and safe reason/correlation telemetry result.
- Given real-host and integration suites and Release build, when run, then required gates pass without weakening Admin or probes.
- Given a domain service submits a trusted effect with its own valid assertion, when it is received, then only that workload is admitted for `eventstore:trusted-effect`; without the assertion, 401 and no admission.
- Given authority mode, when EventStore invokes domain service X for operation O, then the attached assertion names audience X and grants O, and no broader token is sent.
- Given either AppHost mode, when Tenants bootstraps the configured global administrator, then a delegated human credential succeeds and that administrator's authority verifies from the read model.

### Review Findings

Post-build code review, 2026-11-01. The review covers the implementation commits only: EventStore `c4d5455a3`, excluding bookkeeping files, and Tenants `81144734`. It runs in four chunks. Every finding was checked against HEAD `2ad9bfba0`; findings already fixed by later commits are rejected. File:line anchors point at HEAD.

#### Group A — shared ServiceDefaults credential layer (issuer, evaluator, channel token, JwtBearer events, telemetry) and issuer/authority tests

- [x] [Review][Patch] Authority-mode metadata outage is misreported as a 401 `signature-invalid` instead of a 503 `verifier-unavailable` [src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadJwtBearerEvents.cs:24]
  - `ConfigurationManager<OpenIdConnectConfiguration>` derives from `BaseConfigurationManager`, so JwtBearer hands it to Wilson. Wilson 8.23 logs IDX10261 ("Proceeding with token validation") and validates with no signing keys. The result is a `SecurityTokenSignatureKeyNotFoundException`, which `ClassifyFailure` maps to `signature-invalid`.
  - `WorkloadAssertionValidator` prefetches the configuration and returns `VerifierUnavailable`, so the two paths disagree.
  - The fix: prefetch `context.Options.ConfigurationManager` in `MessageReceived` and fail with `VerifierUnavailable` when that throws.
  - The 503 test passes only because its fixture is low-fidelity. `UnavailableConfigurationManager` (`tests/Hexalith.EventStore.DomainService.Tests/DomainServiceTrustBoundaryTests.cs:1024`) implements only `IConfigurationManager<>` and so takes JwtBearer's fallback branch. Make it a `BaseConfigurationManager`.
- [x] [Review][Patch] Trusted-effect submitters start healthy in authority mode without workload client credentials, then every submission fails with 401 at runtime [src/Hexalith.EventStore.DomainService/EventStoreTrustedEffectSubmissionExtensions.cs:35]
  - This is the same failure class P-5 fixed for EventStore.
  - Fix: call `RequireEventStoreWorkloadIssuerClientCredentials()` from `AddEventStoreTrustedEffectWorkloadAssertion`.
- [x] [Review][Patch] Two `AuthorityContract_FailsClosed` cases, `missing-secret` and `insecure-endpoint`, pass by construction [tests/Hexalith.EventStore.Server.Tests/Authentication/JwtWorkloadAssertionIssuerTests.cs:395]
  - The baseline endpoint returns the opaque `authority-token`, which `GetTokenScopeFailure` always rejects.
  - So deleting the `HasClientCredentials` guard or the HTTPS endpoint guard leaves the test green.
  - Fix: use `ScopedWorkloadTokenEndpoint` as the baseline and assert `Calls == 0` for both cases.
- [x] [Review][Patch] The evaluator's future-`iat` guard (`assertion-not-yet-valid`) has no test [src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAssertionEvaluator.cs:47]
  - Without the guard, a future `iat` slips past the `exp - iat` lifetime bound.
  - Add a row with `nbf <= now` and `iat = now+1h` to `DomainServiceTrustBoundaryTests.InvalidCredential_IsDeniedBeforeDomainWork` and to the `DaprInternalAuthenticationHandlerTests` denial theory.
- [x] [Review][Patch] The receiver's `MaximumLifetimeSeconds` cap (1–900) and the `verifier-unconfigured` denial have no test [src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAuthenticationOptions.cs:60]
  - Test that 3600 fails startup in Production.
  - Test that in Development, 3600 makes a valid assertion get 401 `verifier-unconfigured`.
- [x] [Review][Patch] Correlation-ID bounding in denial logs is never tested with a bad header [src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAuthenticationTelemetry.cs:73]
  - Send an oversized `X-Correlation-ID`, or one containing `,`/`=`. Assert that the trace id is logged instead.
- [x] [Review][Patch] The symmetric issuer's lifetime clamp has no test [src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtWorkloadAssertionIssuer.cs:176]
  - The existing assertion passes with the default 120 s.
  - Make it a theory over `LifetimeSeconds` 3600 → 300 and 0 → 1.
- [x] [Review][Patch] The blank-scope-prefix startup rule has no test row [src/Hexalith.EventStore.ServiceDefaults/Authentication/ValidateWorkloadAssertionIssuerOptions.cs:36]
  - Add `authority-blank-audience-prefix` and `authority-blank-operation-prefix` rows, each expected to fail.
- [x] [Review][Patch] Several fail-closed evaluator branches have no test: `caller-ambiguous`, `binding-ambiguous`, `operation-missing` and `algorithm-invalid` [src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAssertionEvaluator.cs:65]
  - Add rows to the existing denial theory.
- [x] [Review][Patch] The rebuilt workload principal still carries the legacy `dapr_caller_app_id` claim [src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadAssertionEvaluator.cs:111]
  - Nothing in `src` or Tenants reads it, and KEEP 1 says the principal holds nothing else.
  - Remove the claim and the `LegacyCallerClaimType` constant.
- [x] [Review][Patch] A configured `APP_API_TOKEN` with leading or trailing whitespace never matches [src/Hexalith.EventStore.ServiceDefaults/Authentication/DaprAppChannelToken.cs:70]
  - Kestrel trims optional whitespace from header values, but the expected value is compared untrimmed.
  - Compare against the trimmed configured value.
- [x] [Review][Patch] `EventStoreHost_InAuthorityModeWithoutWorkloadClient_FailsStartup` depends on the environment [tests/Hexalith.EventStore.Server.Tests/Authentication/ProductionAuthorityAuthenticationTests.cs:67]
  - It uses `Remove` instead of a `null` override, so an ambient `Authentication__WorkloadIssuer__*` value leaks through.
  - It also accepts any `Exception`.
  - Override with `null` and assert an `OptionsValidationException` in the exception chain.
- [x] [Review][Patch] `ScopedWorkloadTokenEndpoint` hides unknown-operation scopes [tests/Hexalith.EventStore.Server.Tests/TestUtilities/ScopedWorkloadTokenEndpoint.cs:148]
  - `KnownOperations.Single(...)` throws inside the handler, and the issuer swallows that as `token-endpoint-unavailable`, so a test expecting `null` passes for the wrong reason.
  - Return 400 for an unknown scope.
- [x] [Review][Patch] The principal remark says workload principals "never carry tenant … claims", but signed `eventstore:bound-tenant` bindings are copied onto them [src/Hexalith.EventStore.ServiceDefaults/Authentication/EventStoreWorkloadAuthenticationDefaults.cs:15]
  - Reword the remark: no tenant grants (`eventstore:tenant`); only signed resource bindings.
- [x] [Review][Patch] The `MaximumAssertionLength` doc says "UTF-8 characters", but the code compares UTF-16 `string.Length` and uses the value as `MaximumTokenSizeInBytes` [src/Hexalith.EventStore.ServiceDefaults/Authentication/EventStoreWorkloadAuthenticationDefaults.cs:78]

**Rejected (Group A):**

- AA-3, `azp` not checked by the authority issuer: low. A mismatch fails closed at the receiver (`caller-not-allowed` or `caller-conflict`), and the fix adds a guard.
- AA-4 / EC-7, the client-credentials requirement can be inert: low. Its only caller (`Server/Configuration/ServiceCollectionExtensions.cs:137-145`) registers the contract first, and the one-line fix could override an explicit configuration binding.
- AA-5, raw request path in denial logs: low. Kestrel caps the request line, ASP.NET request logging records paths anyway, and a single actor id is not a tenant inventory.
- AA-6, `TryAddSingleton(TimeProvider.System)`: false. This is the standard library idiom; a host override with `AddSingleton`/`Replace` still wins, and the OQ8 frozen-clock host overrides it.
- AA-7, every 403 is labelled `operation-not-granted`: low and cosmetic. The fix needs new reason codes.
- AA-8, the gateway tests check only status codes: false. Zero-effect and telemetry proofs live in `DaprInternalAuthenticationHandlerTests` and `DomainServiceTrustBoundaryTests`.
- BH-1 / EC-4, the issuer does not check authority-token lifetime, `iat`, `azp` or `iss`: low. The lifetime constraint is documented (P-16), receivers fail closed with `assertion-stale`, and the fix adds a guard.
- BH-2 / EC-1, an `ArgumentException` from metadata/JWKS escapes `IssueAsync`: carried rejection (EC-7, R2-EC-2). The failure propagates as an invocation failure, which is retried.
- BH-3 / EC-2, a single `_gate` with no backoff: carried rejection (R2-BH-7). The claim that the cache is never invalidated on reload is false at HEAD, because the cache key hashes the issuer configuration.
- BH-4 / EC-3 / EC-5, the issuer does not validate whitespace operations or blank bindings: false. Callers pass only constants. In symmetric mode the key holder can mint anything anyway. In authority mode such a request is rejected as `token-operation-mismatch`. A blank binding fails closed as `binding-ambiguous`.
- BH-5, `jti` is never checked: carried rejection (BH-4, EC-23, R2-BH-3).
- BH-6, the sidecar channel cannot tell peer invocation from delivery: already deferred as D-2, now owned by Stories 5.7 and 5.14.
- BH-7, Development without `APP_API_TOKEN` is anonymous: false at HEAD. `69ea5ce32` requires the channel token in every environment.
- BH-9 / EC-6, symmetric-mode issuer options are not validated: low. This is Development only, logged as 5511 `workload-unconfigured`, and the fix adds validation rules.
- BH-10, no shared receiver startup validation: low. `EventStoreDomainServiceSecurityStartupValidator` covers domain services, Story 5.14's host validator exists at HEAD, and the fix would add a new component.
- BH-11 / EC-8 / EC-9 / EC-11, registration helpers ignore conflicting calls: low or false. No in-repo caller registers conflicting schemes, and a missing sidecar scheme fails loudly.
- BH-12, denial logs can be flooded and correlation IDs forged: low. Correlation values are limited to `[A-Za-z0-9-]{1,128}`, and flooding is a generic rate-limit concern.
- BH-13, no denial metric: not required by the spec.
- BH-14, wrong reason labels and missing `WWW-Authenticate`: false. The `_` arm handles only `Valid`, the channel handler never returns `NoResult`, and no internal caller consumes `WWW-Authenticate`.
- BH-15 remainder (concurrency, the 64 KiB cap, issuer `token-expired`, RS256 wrong audience, clock independence): low. These need new test harnesses, and clock independence is covered by the OQ8 live gate.
- BH-16 partial, unlocked list getters: low. No read runs concurrently with a write.
- BH-18, a user token can pass as a workload assertion: carried. P-16 documents service-account-only workload clients.
- EC-10, null or blank operation names: false. That fails loudly, and callers pass only constants.
- EC-12, `Authentication:Schemes:<scheme>` ordering: low. It fails closed (`verifier-unconfigured`) and needs undocumented configuration.
- EC-13, bearer options are stale after a configuration reload: low. This is standard ASP.NET Core JwtBearer behavior.
- EC-15, `iat` beyond year 9999: carried rejection (R1 EC-14). It needs a trusted signature.
- EC-16, pub/sub redelivery past the assertion lifetime: carried rejection (BH-3, R2-BH-4). The default transport is now `Direct`.

#### Group B — DomainService SDK (route catalog, inventory, startup validator, administrator assertions, trusted-effect handler), Client, Testing.Integration, and their tests

- [x] [Review][Defer] The Tier-3 projection-fault probe has been unauthenticated since this story [tests/Hexalith.EventStore.IntegrationTests/ContractTests/ProjectionMalformedResponseE2ETests.cs:35] — deferred: owner decision 2026-11-01, folded into the existing Aspire-in-CI follow-up. Tier-3 is not gated in CI. Recorded in `deferred-work.md`.
  - `ProjectionMalformedResponseE2ETests` sends `POST /project` straight to `sample` with no `dapr-api-token` and no workload assertion. It now gets 401 and fails at its first assertion whenever Tier-3 runs.
  - The R1/R2 triage logs never recorded this failure.
- [x] [Review][Patch] Domains with no administrator verifier log Warning 5521 `SecurityEvent=WireAdminAssertionRemoved` on every legitimate global-admin request [src/Hexalith.EventStore.DomainService/DomainServiceAdministratorAssertions.cs:111]
  - The gateway adds `actor:globalAdmin` / `IsGlobalAdmin` for every human global administrator, whatever the target domain (`CommandsController.cs:263`, `QueriesController.cs:332`).
  - Only Tenants registers a verifier, so Sample, Parties and other domains raise a false security event on every request, which buries real forgery signals.
  - Fix: log at Warning only when a registered verifier refuses; with no verifier, strip the flag at Debug.
- [x] [Review][Patch] The sample fails startup whenever `EventStore:SampleFaults:MalformedProjectResponse=true` [samples/Hexalith.EventStore.Sample/Program.cs:44]
  - `GET /faults/project-hit-count` has no explicit policy. Its comment relies on a fallback policy that no longer exists: at HEAD the inventory requires an explicit policy on every non-probe endpoint.
  - That flag is exactly what `AspireProjectionFaultTestFixture` sets.
  - Fix: add `.RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload)`, as the comment intends.
- [x] [Review][Patch] The inventory classifies sidecar routes before checking the catalog [src/Hexalith.EventStore.DomainService/EventStoreDomainServiceEndpointInventory.cs:55]
  - A canonical route that also carries `ITopicMetadata` passes with only the sidecar-channel policy, and any mesh peer can satisfy that policy (D-2).
  - Fix: run the catalog check first.
- [x] [Review][Patch] A stale `InternalsVisibleTo Include="Hexalith.EventStore.Testing.Integration"` remains [src/Hexalith.EventStore.DomainService/Hexalith.EventStore.DomainService.csproj:25]
  - Since `06c967cf9`, the harness uses no DomainService internals. Remove the grant.
- [x] [Review][Patch] Development credential warning 5531 logs only `{FailureCount}` [src/Hexalith.EventStore.DomainService/EventStoreDomainServiceSecurityStartupValidator.cs:85]
  - Log the failure messages instead. They are secret-free; the non-Development exception text already includes them.
- [x] [Review][Patch] `SubmitterClient_WithoutIssuableAssertion_SendsNoCredential` cannot detect a credential leak [tests/Hexalith.EventStore.DomainService.Tests/DomainServiceTrustedEffectAssertionHandlerTests.cs]
  - It sends no forwarded `Authorization` and no caller-supplied assertion, so a handler that forwarded either on the issuer-unavailable path would still pass.
  - Add both headers, as the happy-path test does, and assert that the 5542 warning is logged.
- [x] [Review][Patch] Only the channel-token branch of the startup validator is tested [src/Hexalith.EventStore.DomainService/EventStoreDomainServiceSecurityStartupValidator.cs:59]
  - Add a theory next to `ProductionWithoutChannelToken_FailsStartup` with three cases:
    - Production with an invalid `Authentication:JwtBearer` throws and names the section.
    - Production with `Authentication:Workload:MaximumLifetimeSeconds=0` throws.
    - Development without `APP_API_TOKEN` starts, logs 5531, and protected routes still return 401.
- [x] [Review][Patch] A verifier timeout that maps to the bounded 503 has no test [src/Hexalith.EventStore.DomainService/DomainServiceAdministratorAssertions.cs:123]
  - Add a variant to the P-4 test where the verifier throws `TaskCanceledException` while the request token is not cancelled. Expect 503 with `administrator-verifier-unavailable`, the correlation id, and no domain work.
- [x] [Review][Patch] Sidecar-channel admission is only checked as "not 401" [tests/Hexalith.EventStore.DomainService.Tests/DomainServiceTrustBoundaryTests.cs:548]
  - A 403 on every sidecar delivery would still pass. No tokened `GET /dapr/subscribe` is sent, and no real-pipeline request reaches SDK actor routes.
  - Fix:
    - Assert `ShouldNotBeOneOf(Unauthorized, Forbidden)`.
    - Add a tokened discovery request that expects 200.
    - Add a tokened and an untokened `/dapr/config` request.
- [x] [Review][Patch] The 5521 forged-admin log line is never asserted [tests/Hexalith.EventStore.DomainService.Tests/DomainServiceTrustBoundaryTests.cs:175]
  - Pass `CapturingLoggerProvider` into `WireAdministratorFlag_IsHonoredOnlyAfterCurrentVerification` and `QueryAdministratorHint_IsClearedUnlessVerified`.
  - Assert one line for `deny` and none for `allow`. Set the `none` expectation according to the 5521 log-level patch above.
- Note for the Group A legacy-claim patch: `WorkloadPrincipal_IsRebuiltMinimal` asserts that `LegacyCallerClaimType` is present, so that test must change along with the code.

**Rejected (Group B):**

- BH-1 / AA-7 / EC-10, the public `RebuildAsync` throws an `internal` exception: low. At HEAD nothing outside the assembly calls it, and making the exception public would be an API decision for a consumer that does not exist. The stale IVT grant is handled as a patch above.
- EC-11, version drift between the Testing.Integration and DomainService packages: false at HEAD. Testing.Integration uses no DomainService internals.
- BH-4 / EC-12, registering the public endpoint source disables security: false. No host registers it, and if the policies were missing the request would fail loudly with a 500.
- BH-7, the trusted-effect handler's casing, constructor checks and docs: low or false. The route is a constant. A path mismatch fails closed with a 401 at the gateway, and constructor misuse fails loudly.
- BH-8, the 503 is not passed on as retryable through the gateway query invoker: low. That is gateway mapping, and the fix is more than a direct correction.
- BH-9 remainder: low or false. The gateway strips non-canonical `actor:globalAdmin` values and re-adds only `true`. Case-variant duplicate keys are still gated by the verifier. A regression on the non-admin path would be loud.
- BH-11, no `BREAKING CHANGE` marker: not actionable. The commit is published, and the upgrade docs already call this a breaking step.
- AA-1, operational routes are proven only by status codes: low. The authorization middleware short-circuits before the endpoint runs, `/process` carries the zero-work spy, and the allowed-path status is not a boundary property.
- AA-3, the inventory counts the fallback as protection: false at HEAD (`8348bc491`).
- AA-4 / EC-2 / EC-14, the catalog check applies only to POST: false at HEAD (`19bc28a29`). The no-capture part of EC-14 is a carried rejection (R2-EC-10).
- AA-6, the public `ProcessAsync` / `ExecuteAsync` skip the rebuild: low. No production caller bypasses the endpoints, query dispatch rebuilds through `ExecuteWithAdministratorVerificationAsync`, and changing public dispatch semantics is ambiguous.
- AA-8, 5521 logs raw `Domain` / `MessageType` / `CorrelationId`: low. The caller is an authenticated EventStore workload, and the gateway validates those fields.
- AA-9, the shipped harness enforces no credentials: false at HEAD. Descriptor-driven fixtures replaced the harness (`06c967cf9`).
- EC-1, no captured route builder means no inventory: carried rejection (R2-EC-10).
- EC-4, an explicit policy that admits anonymous: carried rejection (R2-BH-8).
- EC-5, binding and job callbacks are not classified as sidecar routes: carried rejection (R2-EC-9).
- EC-6, peer service invocation through the sidecar: carried as D-2.
- EC-7 / EC-15, Development `NotRequired` admits anyone: false at HEAD (`69ea5ce32`).
- EC-8, daprd actor `/healthz` probe: carried rejection (R1 EC-15, false).
- EC-9, resolving a verifier throws: low. That is a loud misconfiguration failure.
- EC-13, the trusted-effect extension used without domain-service security: carried rejection (R2-EC-14).

#### Group C — gateway host, Server, Contracts (projection provenance, notification controller, outbound assertion handler, invokers, wire flags), and their tests

HEAD moved to `7776e64fd` during this group because of concurrent maintenance commits. None of them touches a Story 5.5 file, so the anchors still hold.

Applied 2026-11-01. Release build with 0 warnings. Server.Tests classes `ETagActorIntegrationTests`, `ProjectionChangeNotifierOptionsTests`, `DomainServiceWorkloadAssertionHandlerTests` and `DaprProjectionChangeNotifierTests`: 94/94 passed. A mutation check (503 mapped to 403; configured allow-list ignored) made the new verifier-unavailable and allow-list tests fail as expected. The full Server.Tests suite was not run.

- [x] [Review][Patch] A configured `AllowedPublishers` list is never tested [src/Hexalith.EventStore.Server/Configuration/ProjectionChangeNotifierOptions.cs:69]
  - Every ETag scenario uses the empty-list default, so a regression that ignores the configured list, or drops the trim and blank filter, stays green.
  - Add a theory covering a configured list, a padded list, and a blank-only list (which fails closed). Optionally add a `sample`-publisher scenario in which an `eventstore`-signed provenance gets 403.
- [x] [Review][Patch] The rule rejecting an empty `ProvenanceAudience` has no test [src/Hexalith.EventStore.Server/Configuration/ValidateProjectionChangeNotifierOptions.cs:54]
  - Add `""` and `"   "` rows that are expected to fail.
- [x] [Review][Patch] Callback denials never assert their telemetry, and the controller's 503 `verifier-unavailable` branch is untested [src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs:66]
  - The ETag denial theory checks the status code, that the body is not echoed, and that freshness is unchanged, but not the `RecordDenial` reason or correlation line.
  - Changing 503 to 403 would leave every test green.
- [x] [Review][Patch] The `Provenance` doc comment says binding happens only "when the issuer can bind resource claims" [src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedNotification.cs:24]
  - That contradicts the 2026-10-07 owner decision that all three bindings are mandatory and unbound provenance is denied.
- [x] [Review][Patch] The pub/sub startup refusal always blames "an OIDC authority" [src/Hexalith.EventStore.Server/Configuration/ValidateProjectionChangeNotifierOptions.cs:38]
  - It also fires when no issuer is registered and for symmetric signing in Production. Reword it to cover every case.
- [x] [Review][Patch] Warning 5541 ("sent without a workload assertion") logs the operation but not the target app id [src/Hexalith.EventStore.Server/DomainServices/DomainServiceWorkloadAssertionHandler.cs:84]
  - During an issuer outage that makes the failing service hard to identify. Add the audience (app id) to the message.

**Rejected (Group C):**

- VG-O-1 / BH-11, invoke methods missing from the catalog get no assertion and no warning: carried rejection (VG-O2, R2-VG-O2).
- VG-O-2 / BH-6 / EC-7, the `eventstore` identity, `ProvenanceAudience`, `DaprInternal` audience and `AllowedPublishers` are never cross-checked: carried rejection (BH-13, R2-BH-5). This fails closed, and only on non-production pub/sub.
- AA-1, a body with two `"provenance"` keys keeps the last one: low. The admitted request is exactly what that valid provenance authorizes and grants nothing beyond it. The fix needs a global JSON option or custom body parsing.
- AA-4 / BH-13 / BH-14, gateway "no authority" tests pass by construction, and the principal docs drift: low.
  - The minimal principal is proven on the shared evaluator (`WorkloadPrincipal_IsRebuiltMinimal`).
  - Bearer forwarding is structurally impossible, since the query invoker has no `HttpContext` access.
  - The drift in the claim docs is covered by the Group A legacy-claim and `bound-tenant` remark patches.
- BH-1, permanent denials are redelivered by Dapr: carried rejection (BH-3, R2-BH-4; DROP semantics).
- BH-2 / EC-4, provenance expires before redelivery: carried rejection (BH-3, R2-BH-4, Group A EC-16).
- BH-3 / EC-5, `GroupScope`, `Metadata` and `EntityId` are unsigned, and there is no replay cache: carried rejection (BH-4, R2-BH-3).
- BH-4, the topic binding is recomputed from the body: carried rejection (R2-EC-17).
- BH-5 remainder, the subscription stays registered under Direct, and mixed-version messages arrive at cutover: low. This is transient during a rolling upgrade, and the DROP-semantics rejection carries.
- BH-7 / EC-6, a blank-only `AllowedPublishers` list returns 403: carried rejection (BH-13; fails closed). The missing test is covered by the first patch above.
- BH-8 / EC-1, the outbound handler matches only the path shape and ignores the host: low. No EventStore client sends a Dapr invoke path to a non-sidecar host, and replaying the assertion would also need the receiver's channel token.
- BH-9 / EC-2, namespaced app ids: carried rejection (EC-5, R2-EC-5).
- BH-10 remainder, no issuer health check or metric: low. That would add a component, and the P-5 startup check covers missing configuration.
- BH-12 / EC-3, the notifier returns normally when provenance is null: low. Pub/sub is symmetric-only, non-production and validated at startup. A runtime null is logged as 5551, and throwing would change the auto-notify contract.
- BH-15, `TrustedEffectPolicy` duplicates the policy-name format: false. `ProductionAuthorityAuthenticationTests` posts a valid assertion to `/api/v1/trusted-effects` and expects 400; a mismatched name would return 500 and fail that test.
- BH-16, leftovers of the deleted handler (`AuthenticationSchemeOptions` base class, test file name): low and cosmetic. Both option types bind the same section.
- EC-8, readiness is healthy while non-Development pub/sub deliveries get 401: carried rejection (R2-BH-12).
- EC-9, an assertion plus a human bearer passes plain `[Authorize]` as the human: false. The human is authorized by their own valid bearer, the assertion grants nothing on human routes, and workload-policy routes deny the conflict.

#### Group D — AppHost, Aspire, realm, Tier-3/OQ8 harness, docs, and the Tenants commit `81144734`

Tenants findings were checked against Tenants HEAD `6bc2134d`.

Applied 2026-11-01: the four doc corrections in `security-model.md`, `configuration-reference.md`, `trusted-effects.md` and `upgrade-path.md`, plus the AppHost test. AppHost.Tests `AppHostTrustBoundaryModelTests`: 5/5 passed after a Release build with 0 warnings. A mutation check (secret guard disabled at `HexalithEventStoreTrustedEffectExtensions.cs:90`) made the new assertion fail as expected.

- [x] [Review][Patch] The docs say "every service invocation" carries or needs a workload assertion [docs/guides/security-model.md:348]
  - Also stated in `docs/guides/upgrade-path.md:52`.
  - Delegated-human invocations correctly send a bearer only: Admin.Server, the Admin UI, `sample-api`, `tenants-api` and the Tenants bootstrap. An operator who follows the text and adds assertions to those clients gets `credential-conflict` 401s.
  - Reword to "every internal workload call".
- [x] [Review][Patch] The Development app-channel-token text has been stale since `69ea5ce32` [docs/guides/security-model.md:342]
  - That commit made the token required in every environment: an unconfigured token now denies, and readiness ignores the environment.
  - The docs still say "the header may be absent only when no token is configured" and "required outside `Development`". Same wording in `configuration-reference.md:702`, `trusted-effects.md:28` and `upgrade-path.md:51`.
  - Domain-service startup still fails only outside Development, so keep that sentence.
- [x] [Review][Patch] The docs contradict themselves on assertion lifetime [docs/guides/security-model.md:348]
  - Line 348 says "at most 300 seconds". Line 363 says "default 300, configurable up to 900".
  - State the configurable receiver cap once, and say that lowering it below the issuer's 120 s or Keycloak's 300 s denies every assertion.
- [x] [Review][Patch] The minimal-principal paragraph says "never tenant … claims" [docs/guides/security-model.md:350]
  - Signed `eventstore:bound-tenant` bindings are copied onto the principal. Reword it together with the Group A `EventStoreWorkloadAuthenticationDefaults.cs:15` remark patch.
- [x] [Review][Patch] The secret check on the parameter-id overload of `WithEventStoreWorkloadClientCredentials` has no test [src/Hexalith.EventStore.Aspire/HexalithEventStoreTrustedEffectExtensions.cs:92]
  - Only the string-id overload's throw is asserted. Add `Should.Throw<ArgumentException>` for a non-secret parameter with the parameter-id overload.
- [x] [Review][Defer] Publish mode and the deploy runbook give domain services no `APP_API_TOKEN` and no workload-client wiring [src/Hexalith.EventStore.AppHost/Program.cs:421] — deferred to Stories 5.6–5.8 (backlog). This spec forbids claiming topology parity. Recorded in `deferred-work.md`.
- [x] [Review][Defer] The deployment and troubleshooting guides do not cover the domain-service channel token and JWT contract, the EventStore workload client, or the new 5501/5511/5541/5551/2005/2006 events [docs/guides/troubleshooting.md] — deferred to Story 5.9 (backlog). Recorded in `deferred-work.md`.
- [x] [Review][Defer] The Keycloak workload-token exchange against the shipped realm has never been tested [src/Hexalith.EventStore.AppHost/KeycloakRealms/hexalith-realm.json] — deferred: needs the Aspire/Keycloak CI lane. Recorded in `deferred-work.md`.
- [x] [Review][Defer] The Tenants Development bootstrap token has never been sent through the real gateway; it is checked only against test-written validation parameters [references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/Bootstrap/TenantBootstrapHostedServiceTests.cs] — deferred with the live Keycloak item to the Aspire-in-CI follow-up. Recorded in `deferred-work.md`.
- [x] [Review][Defer] The Tenants bootstrap and host-route security tests run in no blocking CI lane, beyond the classes D-3 names [references/Hexalith.Tenants/tests] — deferred: widens D-3 (same blocker). Recorded in `deferred-work.md`.

**Rejected (Group D):**

- BH-4 / VG-2, the Tenants AppHost did not adopt the workload client or channel tokens: false at Tenants HEAD. `Program.cs` now wires `WithEventStoreWorkloadClientCredentials`.
- BH-7, the server did not bind the bootstrap target to the acting user: false at Tenants HEAD (`bd81ec6e`).
- BH-5 / EC-4, the realm hard-codes audience scopes for `sample` and `tenants` only: low. This is the local development realm, the runtime 5511 event names the missing scope, and generating scopes is more than a direct correction.
- BH-6 / EC-5 / EC-6, trusted-effect submitter provisioning is half automated: low. The local topology has no submitter, the index-based allow-list entries come only from this API, and the fix would add realm generation.
- BH-8 / EC-7, ROPC and the hard-coded Keycloak token path: carried as D-5. The missing HTTPS check is fixed at Tenants HEAD.
- BH-9, one failed token request skips the bootstrap until restart: low. At Tenants HEAD this is deliberate and documented ("a restart makes one new attempt").
- BH-10 / EC-9 / AA-7, the readiness probe uses `/alive`: carried rejection (R2-BH-12). P-2 sanctions an anonymous probe.
- BH-11 / AA-6, Tenants has no 403 test for a wrong-operation `/project` call or the subscribe channel: low. The startup inventory already refuses a host override that lacks its catalog or sidecar policy.
- BH-12 / EC-10, the "No visible tenants" guard was inverted: carried as D-4 and P-18.
- BH-13 / AA-4: merged into the lifetime patch above.
- BH-14, the upgrade checklist's ordering and length: low and editorial. The stale "Outside `Development`" wording is covered by the channel-token patch.
- BH-15, EventStore still sends a call it knows will be denied: low. It fails closed, and this is the established design (R1 BH-12).
- BH-16, no breaking-change marker, and the `TenantBootstrapHostedService` constructor changed: not actionable, because the commits are published.
- EC-2, calling `WithGeneratedEventStoreAppChannelToken` twice: carried rejection (R1 EC-16).
- EC-8, the Tenants Development bootstrap token's audience: low. It is Development only, the AppHost gives both hosts `HexalithEventStoreSecurityOptions.DefaultAudience` (`Program.cs:595`), and a mismatch fails visibly as a bootstrap failure.
- EC-11, a submitter client without the opt-in assertion handler goes undetected: low. This is a documented upgrade step, and detecting it would require inspecting HttpClient registrations.

#### Post-merge local correction review — 2026-12-05

- [x] [Review][Patch] `[DisableRateLimiting]` on `ProjectionNotificationController.OnProjectionChanged` unconditionally exempts unauthenticated and forged requests from `GlobalLimiter` [src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs:43]
  - **Severity / Sources:** `high` (`acceptance-auditor+blind-hunter+edge-case-hunter+verification-gap`)
  - **Evidence:** `UseRateLimiter()` runs before `UseEventStoreHttpHostSecurity()` and `UseAuthorization()` in both `Program.cs:49-66` and `ProjectionSubscriptionMetadataTests.cs:31-35`. ASP.NET Core's `RateLimitingMiddleware` bypasses `GlobalLimiter` unconditionally when `IDisableRateLimitingAttribute` is on the matched endpoint, so unauthenticated/missing/wrong/duplicate-token `POST /projections/changed` floods bypass the `"anonymous"` partition and repeatedly invoke `EventStoreHttpEndpointInventory.ValidateAsync` and `DaprSidecarChannelAuthenticationHandler` (`InternalAuthenticationDenied` logging). Violates QM-1 (scoped to authenticated calls), bounded denial telemetry, and the `EventStoreRateLimitPartition` invariant.
  - **Fix:** Remove `[DisableRateLimiting]` from `OnProjectionChanged`; instead, exempt only the exact retired `ProjectionNotificationController.OnProjectionChanged` endpoint inside `AddEventStore()`'s `GlobalLimiter` (`tenantLimiter` and `consumerLimiter`) via `RateLimitPartition.GetNoLimiter(...)` when `DaprAppChannelToken.Verify(context.Request, configuration[DaprAppChannelToken.ConfigurationKey], isDevelopment: false) == DaprAppChannelTokenStatus.Valid` (matching `EventStoreRateLimitPartition.TrustedActorKey`), keeping unauthenticated traffic in `"anonymous"`.
- [x] [Review][Patch] Package-composition rate-limit test no longer proves non-consumption of the shared `"sidecar:verified"` permit or repeated unauthenticated `429` throttling [tests/Hexalith.EventStore.Server.Tests/Controllers/ProjectionSubscriptionMetadataTests.cs:48-62]
  - **Severity / Sources:** `medium` (`blind-hunter+verification-gap`)
  - **Evidence:** Removing the pre-`/domain-events` authorized `POST /projections/changed` request leaves only an authorized call after `/domain-events` has already exhausted the 1-permit `"sidecar:verified"` bucket, so a regression that consumes a permit on `/projections/changed` before returning `404` would starve active callbacks undetected. In addition, sending only one unauthenticated `POST /projections/changed` never verifies that repeated unauthenticated calls hit `429 TooManyRequests`.
  - **Fix:** Under `PermitLimit = 1` / `ConsumerPermitLimit = 1`, send an authorized `POST /projections/changed` (asserting empty `404`, null `Retry-After`, `cloudEventsEntries == 0`) *before* `/domain-events` (proving `/domain-events` still gets `200 OK`), keep the post-`429` authorized `/projections/changed` check, and send a second unauthenticated `POST /projections/changed` asserting `429 TooManyRequests` with `Retry-After`.
- [x] [Review][Patch] Upgrade guide package-composition snippet omits `app.UseRateLimiter()`, diverging from `Program.cs` and `ProjectionSubscriptionMetadataTests` [docs/guides/upgrade-path.md:62-68]
  - **Severity / Sources:** `medium` (`acceptance-auditor+blind-hunter`)
  - **Evidence:** `ProjectionSubscriptionMetadataTests.cs:31-35` and `Program.cs:49-66` call `app.UseRouting(); app.UseAuthentication(); app.UseRateLimiter(); app.UseEventStoreHttpHostSecurity(); app.UseAuthorization(); app.UseRetiredProjectionNotificationRefusal();`, whereas `docs/guides/upgrade-path.md:62-68` omits `app.UseRateLimiter();`. A package consumer following the guide verbatim leaves the rate limiter registered by `AddEventStore()` inactive.
  - **Fix:** Add `app.UseRateLimiter();` between `app.UseAuthentication();` and `app.UseEventStoreHttpHostSecurity();` in `docs/guides/upgrade-path.md:63-64`.
- [x] [Review][Patch] `NativeDispatchDiagnosticsTests` keeps stringly-typed private reflection on `InvokeNativeAsync` despite `InternalsVisibleTo` [tests/Hexalith.EventStore.Server.Tests/Routing/NativeDispatchDiagnosticsTests.cs:190-195]
  - **Severity / Sources:** `medium` (`blind-hunter`)
  - **Evidence:** `Hexalith.EventStore.ServiceDefaults.csproj:9` already declares `<InternalsVisibleTo Include="Hexalith.EventStore.Server.Tests" />`, yet `NativeDispatchDiagnosticsTests.cs:190-195` still binds `TechnicalHttpRouteCatalogReceiver.InvokeNativeAsync` via `GetMethod(..., BindingFlags.NonPublic)!.CreateDelegate<...>()`, preserving the exact compile-clean/runtime-fail blind spot that broke 5 CI tests on `main` after PR #421.
  - **Fix:** Change `InvokeNativeAsync` in `src/Hexalith.EventStore.ServiceDefaults/Routing/TechnicalHttpRouteCatalogReceiver.cs:339` from `private` to `internal` (no public API change) and invoke `receiver.InvokeNativeAsync(context, next, endpoint, native)` directly in `NativeDispatchDiagnosticsTests.cs`.
- [x] [Review][Defer] Deferred-work ledger retains two pre-existing superseded projection-callback DTO binding entries and new QA-4 entry omits its finding ID prefix [_bmad-output/initiative-eventstore/deferred-work.md:7170-7220] — deferred: pre-existing ledger entries / agent tracking ledger hygiene (missing `status: open` claim refuted by surrounding open entries in this section). Recorded in `deferred-work.md`.

**Rejected (Post-merge local correction review — 2026-12-05):**

- `blind-hunter` (F6), missing quota-exhaustion coverage in `ETagActorIntegrationTests` and `MvcFallback_RefusesMalformedBodyWithoutEarlyMiddleware`: `low`. `ProjectionSubscriptionMetadataTests` already exercises the identical `AddEventStore()` `GlobalLimiter` + security middleware order as `Program.cs`, and `MvcFallback` isolates the MVC filter without early middleware; adding extra test fixtures adds complexity without covering a distinct code path.
- `blind-hunter` (F9), `Stopwatch.GetTimestamp()` placed after `budget.CancelAfter()` and blackhole catch accepting `DaprException` in `SignalRDaprDistributionRuntimeProofTests.cs:401-417`: `low`. Microsecond timestamp offset against a 500 ms scheduling allowance is negligible, and both sidecars are verified healthy immediately before and after the fault; tightening the pre-existing catch adds test parameter complexity/brittleness.
- `blind-hunter` (F10), incomplete Allman brace normalization across pre-existing declarations/blocks in `ProjectionChangeNotifierOptionsTests.cs`, `ETagActorIntegrationTests.cs`, and `DaprProjectionChangeNotifierTests.cs`: `low`. Unchanged pre-existing formatting outside PR #421's touched declarations (`NotifyProjectionChangedAsync_DirectTransport_CanonicalizesTenantForActorAndBroadcast` was not touched in PR #421); widening edits adds noise without functional benefit.
- `blind-hunter` (F12), inaccurate parity claims and run-by-run log bulk in `story-internal-and-domain-service-trust-boundary-plan.md`: rejected per triage rule (fix edits the spec under review); the underlying code and documentation discrepancies are already tracked in the `[DisableRateLimiting]` and `upgrade-path.md` patches above.

## Implementation Notes

Review loop 1 re-derivation (2026-10-07). The loop-0 derivation was restored from its out-of-tree backup as the KEEP baseline, then amended for BS-A/BS-B/BS-C and P-1…P-18.

- **BS-C (authority issuer):** `JwtWorkloadAssertionIssuer` requests one client-credentials token per (audience, operation) with scopes `eventstore-audience.<audience>` and `eventstore-operation.<operation with ':' → '.'>` (`WorkloadAssertionIssuerOptions.AudienceScopePrefix`/`OperationScopePrefix`), caches per pair, and attaches/caches a token only when `aud` is exactly the requested audience and `eventstore:operation` exactly the requested operation (`GetTokenScopeFailure`). The realm `eventstore` client has no mappers, `defaultClientScopes: []`, and the seven audience/operation scopes as optional client scopes; the realm sets `attributes.CreateDefaultClientScopes=true` because declaring `clientScopes` otherwise suppresses Keycloak's built-in scopes (Keycloak 26.6 `RealmManager.importRealm` creates them before clients are imported).
- **BS-A (trusted-effect submitters):** `DomainServiceTrustedEffectAssertionHandler` + `IHttpClientBuilder.AddEventStoreTrustedEffectWorkloadAssertion()` (DomainService) attach the domain service's own assertion (`azp` = `Authentication:WorkloadIssuer:Workload`, defaulting to `EventStore:DomainService:AppId`; audience `eventstore`; operation `eventstore:trusted-effect`) to `HttpTrustedEffectSubmitter.Route` only. `AddEventStoreDomainServiceSecurity` registers the issuer. Provisioning is the reusable Aspire API `WithEventStoreTrustedEffectSubmitter(appId)` (EventStore `AllowedCallers`) and `WithEventStoreWorkloadClientCredentials(...)`; the local AppHost topology has no trusted-effect submitter, so it allow-lists nobody.
- **BS-B (bootstrap):** `TenantBootstrapCredentialProvider` (Tenants) uses the administrator's own ROPC token in authority mode (sent only when `sub` equals `Tenants:BootstrapGlobalAdminUserId`) or, in Development only, a 120 s HS256 token for that user signed with the shared `Authentication:JwtBearer` key. Without a credential the command is not sent (event 2006). Production credential documented in `security-model.md#global-administrator-bootstrap-credential` and Tenants `production-auth-readiness.md`.
- **Hardening:** gateway default policy = JwtBearer only (P-1); readiness probe → `POST /v1.0/invoke/sample/method/alive` (P-2); inventory requires `EventStoreSidecarChannel` on `dapr/subscribe`, `ITopicMetadata` routes, `/dapr/config`, `/healthz`, `/actors/*`, and counts a fallback only with `DenyAnonymousAuthorizationRequirement` (P-3/P-7); verifier failure → empty 503 + reason `administrator-verifier-unavailable` + correlation (P-4); `RequireEventStoreWorkloadIssuerClientCredentials` (ValidateOnStart) on EventStore (P-5); discovered token endpoint cached only after validation (P-6).
- **Verification evidence (2026-10-07):** Release solution build 0 warnings/0 errors. DomainService.Tests 492/492; AppHost.Tests 145/145; QueryRouting.Tests 14/14; Contracts.Tests 2264 (2 skipped, 0 failed); Server.Tests 3906 with 1 failure = the pre-existing `SecretsProtectionTests` hit on `evidence/6-1-p1r-remediation/source-candidate.diff:2590` (re-run with the new untracked files intent-added in a temporary `GIT_INDEX_FILE`: no new hit). IntegrationTests `DaprInvocationReadinessProbeTests` 12/12. Tenants (`-p:UseHexalithProjectReferences=true`, Debug): Server.Tests 825/825; IntegrationTests `CommandApiRuntimeIntegrationTests` + `DomainServiceEndpointsTests` pass except the pre-existing `Commands_endpoint_rejects_client_supplied_globalAdmin_extension_metadata`.
- **Coordinator review fixes (2026-10-07):** OQ8 fixture gives every node and its own daprd a per-node `APP_API_TOKEN` and the sample node the symmetric JwtBearer contract plus `EventStore__DomainService__AppId`; the shipped harness `/process` rebuilds administrator context (`InternalsVisibleTo` Testing.Integration, 503 on verifier failure) and `TenantsDaprTestFixture` registers `TenantsGlobalAdministratorVerifier` over a read model seeded with `test-user`; the issuer accepts numeric-string `expires_in` and has refresh/exp-clamp tests on `FakeTimeProvider`; `security-model.md` corrected (403 `operation-not-granted`, gateway `/dapr/subscribe` and actor routes not yet channel-protected, symmetric key also forges human tokens). Workload-assertion issuance, caching, and evaluation use the dedicated `WorkloadSecurityClock` (default `TimeProvider.System`, never the host's `TimeProvider`), so a host business clock such as OQ8's frozen file clock no longer expires every assertion.
- **Not run / residual risk:** no Tier-3 (Aspire + Dapr) run and no live Keycloak token exchange, so the realm scope design, the Keycloak-mode bootstrap, and the `/alive` readiness probe are proven by model/unit/TestServer tests only. Tenants `AspireTopologyTests`/`TenantsUiRouteSmokeTests` fail in this environment because the Tenants AppHost gives `eventstore`/`eventstore-admin` no `Authentication:JwtBearer` contract (Story 5.3 guard), which this story did not touch.

## Spec Change Log

- **2026-10-07 — owner decision (step-03 matrix audit, projection-callback row):** client-credentials tokens from an OIDC authority cannot carry per-notification tenant/topic bindings, and the first implementation admitted unbound provenance (`CrossProcessPath_UnboundAuthorizedPublisher_RegeneratesOnlyTheNotifiedScope`), contradicting the frozen binding decision. The single Keycloak workload token also reached every domain service, so any domain service could replay it for any tenant. Owner chose **mandatory binding + Direct transport**: the receiver denies unbound or partially bound provenance; the authority-mode issuer refuses bound requests; `Transport` defaults to `Direct` and `PubSub` is refused at startup without a binding issuer. Frozen intent unchanged. Known cost: no pub/sub redelivery for freshness in authority mode; multi-replica broadcast relies on the SignalR backplane.

- **2026-10-07 — review loop 1 → bad_spec loopback (code reverted to baseline; loop-0 derivation backed up out of tree).**
  - *Triggering findings:*
    - **BS-A (high)** — the documented `HttpTrustedEffectSubmitter` typed-reminder path sends no workload assertion, so every trusted-effect submission now gets 401.
    - **BS-B (high)** — the global-administrator bootstrap lost its authorized path once the `tenants` app-id allow-list went. Symmetric mode, which the Tier-3 contract fixture uses, gets 401, and the production delegated credential is undocumented.
    - **BS-C (medium)** — the authority-mode issuer returned one cached token carrying every audience and every operation, ignoring the requested audience and operation.
  - *Amended:* Code Map (trusted-effect submitter, Tenants bootstrap, gateway default policy, Tier-3 probe), new Execution tasks and ACs, Design Notes, and Verification.
  - *Known-bad states avoided:*
    - A domain service that cannot prove itself to the gateway.
    - A Tenants bootstrap that only works through an app-id grant.
    - One multi-audience, all-operation authority token shared across domain services.
    - Accepting unbound projection provenance (see the 2026-10-07 owner decision above).
  - *Patch-level findings folded into the new tasks:* P-1 to P-18 in the Review Triage Log.
  - *Defers pending loop exit:* D-1 to D-4.
  - **KEEP**, which worked and must survive re-derivation:
    1. **Shared ServiceDefaults/Authentication layer.**
       - `DaprAppChannelToken` does a constant-time check with statuses Valid, NotRequired (Development only), Unconfigured, Missing, Duplicate and Invalid.
       - The workload scheme is a named JwtBearer per receiver, configured through `JwtBearerAuthenticationContract` with the receiver's own audience.
       - JwtBearer events deny before validation for: a bad channel token, a duplicate or oversize assertion header, an `Authorization` header alongside an assertion, a caller outside the allow-list, and a `dapr-caller-app-id` that conflicts (used only to deny).
       - An assertion must satisfy `exp - iat <= 300 s`.
       - The principal is rebuilt minimal: `workload:<caller>`, `eventstore:workload`, operations and bindings, nothing else.
       - Denials use bounded `WorkloadAuthenticationReasons` codes and EventId 5501 with a correlation ID; verifier-unavailable maps to 503.
    2. **DomainService.**
       - Route catalog `EventStoreDomainServiceRoutes` maps each route to an operation and a policy.
       - Uses `RequireEventStoreDomainServicePolicy`, an any-workload fallback, and the sidecar-channel policy on subscribe, subscription and actor routes (stripping the framework's anonymous metadata).
       - The anonymous `/` root is removed; only `/health`, `/alive` and `/ready` stay anonymous.
       - An `IHostedLifecycleService` startup inventory fails on weak overrides or extra anonymous endpoints, and outside Development on a missing channel token, JWT contract or audience.
       - `DomainServiceAdministratorAssertions` keeps the wire admin flag only when every registered `IDomainServiceAdministratorVerifier` confirms. In Tenants, `TenantsGlobalAdministratorVerifier` checks the global-administrators read model, and the query handlers ignore the wire flag.
    3. **Outbound.**
       - An `IHttpMessageHandlerBuilderFilter` adds `DomainServiceWorkloadAssertionHandler` to every factory client; all EventStore domain-service invokers use `IHttpClientFactory`.
       - The handler strips `Authorization` and any inbound assertion.
       - `DaprDomainQueryInvoker` no longer forwards the bearer.
    4. **Gateway.**
       - `DaprInternalAuthenticationHandler` is deleted, and `DaprInternal` becomes the workload scheme (audience `eventstore`).
       - The policy scheme selects it only when the assertion header is present.
       - Trusted effects require `eventstore:trusted-effect`, and the workload comes from the rebuilt claim.
    5. **Projection provenance (owner decision).**
       - All three bindings are mandatory (`binding-missing` / `binding-mismatch`).
       - `IWorkloadAssertionIssuer.CanBindResources`; the authority-mode issuer refuses bound requests.
       - `Transport` defaults to `Direct`, and `PubSub` is refused at startup without a binding issuer.
       - `Provenance` is redacted in `PrintMembers`.
       - The realm client grants neither `projection:notify` nor the `eventstore` audience.
    6. **AppHost.**
       - A per-run `APP_API_TOKEN` is shared between each app and its own sidecar via `HexalithEventStoreAppChannelExtensions`. This is verified: CommunityToolkit copies the sidecar's `EnvironmentCallbackAnnotation`s onto the `daprd` executable.
       - The `tenants` allow-list is removed.
       - The Keycloak `eventstore` client is confidential, with a secret placeholder and a lifetime of 300 s or less.
       - Domain services get the shared JWT contract.
    7. **Tests that proved valuable.**
       - TestServer real-pipeline suites: `DomainServiceTrustBoundaryTests`, `DaprInternalAuthenticationHandlerTests` (via `WebApplicationFactory`), the ETag callback denial theory including unbound and partially bound provenance, and the route-inventory tests.
       - AppHost model tests and issuer tests.
       - Avoid literal secrets in tests; the secret scan flags them.
    8. **Verification approach.**
       - Run built test assemblies directly.
       - Build Tenants tests with `-p:UseHexalithProjectReferences=true`.
       - Pre-existing, unrelated failures: the `SecretsProtectionTests` hit on `evidence/6-1-p1r-remediation/source-candidate.diff:2590`, and Tenants `Commands_endpoint_rejects_client_supplied_globalAdmin_extension_metadata` (source `CommandsController` strips the key since `b51978dd`).

## Review Triage Log

Review loop 1 (2026-10-07). Layers: Blind Hunter (BH), Verification Gap (VG), Edge Case Hunter (EC). Routes: bad_spec → loopback; patch and defer entries are moot this loop. Patches are folded into the new tasks, and defers are appended to `deferred-work.md` when the loop exits.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH-1 | medium | BS-C bad_spec | `JwtWorkloadAssertionIssuer.AcquireClientCredentialsAsync` caches one token and ignores `request.Audience` and `request.Operation`. `AuthorityContract_UsesCachedClientCredentialsToken` proves the same token goes to `sample` and `tenants`. Cross-service replay is blocked only by the `dapr-caller-app-id` conflict check. |
| BH-2 | low | P-17 patch (docs) | The AppHost hands the same HS256 key to EventStore and the domain services; any holder can mint any assertion. Development/break-glass only, but undocumented. |
| BH-3 | low | rejected | Expired or denied provenance is retried by Dapr. Pub/sub is now refused in production, so this affects non-production symmetric mode only, and the fix (DROP semantics) is more than a direct correction. |
| BH-4 | low | rejected | `GroupScope`/`Metadata` are unbound and there is no `jti` replay cache. Replay stays within the same tenant and projection for at most 300 s, in non-production pub/sub only, and the fix adds complexity. The topic binding duplicates the tenant and projection bindings, which is harmless. |
| BH-5 | low | P-1 patch | A workload principal passes plain `[Authorize]` on the gateway. Every current controller still checks `sub`, tenant or admin claims (Commands, Queries, Streams, CommandStatus, Replay, Admin filters), so this is defense in depth. Fix: `JwtBearer`-only default policy. |
| BH-6 | high | D-1 defer | `src/Hexalith.EventStore/Program.cs:47-48` maps `MapSubscribeHandler`/`MapActorsHandlers` without authorization. This predates the story and is not in its diff. The readiness sub-claim is low. |
| BH-7 | medium | D-2 defer | The sidecar-channel policy cannot tell pub/sub delivery from peer service invocation, because the receiving sidecar adds the token to every call. Domain-event and subscription routes were fully anonymous before this story, so the exposure is pre-existing and only partly mitigated. |
| BH-8 | medium | P-16 patch (docs) | `WorkloadAssertionEvaluator` rejects `exp - iat > MaximumLifetimeSeconds` (at most 900), which Entra-style IdPs cannot issue. The service-account-only and per-domain-service audience requirements are undocumented. |
| BH-9 | medium | BS-B bad_spec | The AppHost now gives `tenants` the local administrator password for the ROPC bootstrap, and no production bootstrap credential is documented. Same root cause as EC-18. |
| BH-10 | low | P-8 patch | `DaprProjectionChangeNotifierSignalRTests...PubSubTransport_DoesNotCallBroadcaster` builds the notifier without an issuer, so it takes the early return and passes vacuously. |
| BH-11 | low | P-18 patch (docs) | `TenantsGlobalAdministratorVerifier` reads an eventually consistent read model while the docs say "current". |
| BH-12 | low | rejected | An identity-provider outage appears as `assertion-missing` 401. `DaprDomainServiceInvoker` turns it into an `HttpRequestException`, which follows the same retry path as other infrastructure failures. |
| BH-13 | low | rejected | No cross-check between `ProvenanceAudience` and the `DaprInternal` audience, and a blank-only publisher list yields an empty set. Both fail closed, affect non-production pub/sub only, and the fix is a guard. |
| BH-14 | false | rejected | CommunityToolkit `DaprDistributedApplicationLifecycleHook.cs:223` copies the sidecar's `EnvironmentCallbackAnnotation`s onto the `daprd` executable, so `APP_API_TOKEN` reaches `daprd`. |
| BH-15 | low | P-15 patch | Array-valued operations are tested (the `Assertion`/`RsaAssertion` helpers). A multi-value `aud` (Keycloak-shaped) token is not. |
| VG-1 | gap | P-9 patch | No test feeds an assertion carrying `sub`, `global_admin`, roles or tenant claims and checks that the rebuilt principal has none of them. |
| VG-2 | high | BS-A bad_spec | `HttpTrustedEffectSubmitter` (the documented `typed-reminders.md:248-251` setup) sends no `X-Hexalith-Workload-Assertion`. The gateway routes it to JwtBearer, so every submission gets 401. |
| VG-3 | gap | P-10 patch | No test publishes through the real `DaprProjectionChangeNotifier` (both overloads) and delivers the result to `/projections/changed`. |
| VG-4 | low | P-8 patch | Duplicate of BH-10. |
| VG-5 | gap | P-11 patch | Deny-on-unconfigured outside Development (`DaprAppChannelToken.Verify` returning `Unconfigured`) lost its only request-level test. |
| VG-6 | gap | P-12 patch | Publish-mode `external-eventstore-workload-client-*` wiring, the parameter's secret flag, and the `sample` JWT contract are not asserted. |
| VG-7 | gap | P-13 patch | The "every verifier must confirm" rule is untested; all tests register one verifier or none. |
| VG-8 | medium | D-3 defer | The Tenants source-mode tests run in no CI lane. The fix edits `.github/workflows/ci.yml`, an OQ8 worktree-hashed gate input, so it needs coordination. |
| VG-9 | gap | P-14 patch | The `ProjectionChangedNotification.PrintMembers` redaction is untested. |
| VG-O1 | high | P-2 patch | `DaprInvocationReadinessProbe` posts to `/v1.0/invoke/sample/method/admin/operational-index-metadata` without an assertion, gets 401 indefinitely, and blocks every Tier-3 fixture. |
| VG-O2 | low | rejected | Custom `DomainServiceRegistration.MethodName` routes outside the catalog get no assertion. No configuration in the repo uses one, and the fix adds mapping complexity. |
| EC-1 | medium | D-2 defer | Duplicate of BH-7. |
| EC-2 | medium | P-3 patch | A host that pre-maps `MapSubscribeHandler` or actor handlers without the sidecar-channel policy falls through to the any-workload fallback: subscription discovery gets 401 and the inventory stays silent. Tenants did exactly this before the diff. |
| EC-3 | low | rejected | Duplicate of BH-3. |
| EC-4 | low | rejected | The audience falls back to `DAPR_APP_ID`, then `ApplicationName` (`EventStoreDomainServiceExtensions.cs:510-511`). That pre-existing identity fallback works when the app id is configured, and the fix is a guard. |
| EC-5 | low | rejected | Namespaced app ids and path-prefixed Dapr endpoints. No configuration uses them, and the fix adds parsing. |
| EC-6 | medium | BS-C bad_spec | Duplicate root cause of BH-1: a receiver missing from the authority token's audiences gets 401 with no startup signal. |
| EC-7 | low | rejected | Metadata-discovery exceptions outside the catch filter would propagate as invocation failures, which are retried. Even if real, this is low. |
| EC-8 | low | rejected | A missing `expires_in` with a token lifetime under 60 s. Keycloak always returns `expires_in`. |
| EC-9 | low | P-6 patch | `_discoveredTokenEndpoint` is assigned before the scheme check, so an invalid endpoint stays cached until restart. Fix: move the assignment after validation. |
| EC-10 | low | P-1 patch | Duplicate of BH-5. |
| EC-11 | low | rejected | Duplicate of BH-13. |
| EC-12 | medium | P-5 patch | In authority mode without `WorkloadIssuer` client credentials, EventStore starts healthy, and every domain-service call then gets 401 at runtime, signalled only by log 5511. |
| EC-13 | low | P-7 patch | `hasFallbackPolicy` is true for any fallback, including one that does not deny anonymous. |
| EC-14 | low | rejected | An `iat` above the maximum date throws, but reaching it needs a trusted signature. |
| EC-15 | false | rejected | Domain modules wire the Dapr app-health check to `/alive` (anonymous; `HexalithEventStoreDomainModuleExtensions.cs:14`). Current Dapr's actor runtime does not probe `/healthz`; its `healthEndpoint` field is unused. |
| EC-16 | low | rejected | A duplicate parameter fails loudly when the model is built; nothing calls the extension twice. |
| EC-17 | low | P-8 patch | Duplicate of BH-10. |
| EC-18 | high | BS-B bad_spec | In symmetric mode `TenantBootstrapHostedService` acquires no token, so the request falls to JwtBearer and gets 401. The admin read model stays empty, and the Tier-3 `AspireContractTestFixture` pins `EnableKeycloak=false`. |
| EC-19 | maybe-false (medium if true) | D-4 defer | Removing the wire-claim path could bring back "No visible tenants" if the global-administrators projection is empty or lagging. To settle: confirm in a Tier-3 run that the projection is populated after `BootstrapGlobalAdmin`. |
| EC-20 | high | BS-B bad_spec | Same root cause as EC-18: verified human administrators lose authority when bootstrap cannot populate the read model. |
| EC-21 | medium | BS-C bad_spec | Duplicate of BH-1. |
| EC-22 | medium | P-4 patch | An administrator-verifier exception escapes as an unhandled 500 with no bounded reason or correlation telemetry (AC: "verifier failure → bounded denial"). |
| EC-23 | low | rejected | Same root cause as BH-4 (no replay cache). AC "duplicate proof" is met for duplicated credentials. |

Review loop 2 (2026-10-07, on the loop-1 re-derivation). This round's diff excludes the spec and other sessions' files. There are no bad_spec or intent_gap entries, so patches and defers are processed normally.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R2-BH-1 | high | carried D-1 defer, plus P2-5 doc patch | Carried from BH-6: `src/Hexalith.EventStore/Program.cs:47-48` is still unprotected and predates this story. New, low: `security-model.md` says the gateway checks the channel token on actor callbacks and `/dapr/subscribe`, but only `/projections/changed` is protected. |
| R2-BH-2 | medium | carried D-2 defer | Same claim as BH-7: the sidecar-channel policy cannot tell peer service invocation from a sidecar delivery. |
| R2-BH-3 | low | carried rejected | Same claim as BH-4: `GroupScope`/`Metadata` are unbound and there is no `jti` replay cache. |
| R2-BH-4 | low | carried rejected | Same claim as BH-3: denials are retried by Dapr, and a stale dead-letter replay is denied. Pub/sub is non-production only. |
| R2-BH-5 | low | carried rejected | Same claim as BH-13: `ProvenanceAudience` is not cross-checked. |
| R2-BH-6 | low | rejected | Receivers accept a token naming several audiences or operations if it includes theirs. The authority grants no audience or operation by default, the issuer attaches only exactly-scoped tokens, and a compromised client could request each scope separately anyway. A strict single-audience check would risk rejecting valid IdP-shaped tokens. |
| R2-BH-7 | low | rejected | One `_gate` serializes cache misses across (audience, operation) pairs. Misses happen about once per pair per ~270 s, and the fix (per-pair gates and failure backoff) adds complexity for a rare slow-IdP case. |
| R2-BH-8 | low | rejected | The inventory treats explicit authorization metadata on non-catalog routes as compliant, by design. Tenants hosting the gateway controllers (`Program.cs:152` `AddApplicationPart`) predates this story, and the unregistered trusted-effect policy there was already an unregistered-scheme error before it. |
| R2-BH-9 | medium | D-5 defer | `TenantBootstrapCredentialProvider` keeps the original bootstrap's hard-coded Keycloak path (`/protocol/openid-connect/token`), ROPC, and lack of an HTTPS check. That logic predates this story; it was moved here from `TryAcquireAccessTokenAsync`. Non-Keycloak authorities cannot bootstrap. |
| R2-BH-10 | low | P2-5 patch (docs) | The symmetric key also signs human JwtBearer tokens, so a holder can impersonate human global administrators. The docs only say "any assertion". |
| R2-BH-11 | false | rejected | Keycloak reads the `CreateDefaultClientScopes` realm attribute on import (`RealmManager.isCreateDefaultClientScopes`), confirmed by the VG layer from Keycloak source. |
| R2-BH-12 | low | rejected | The `/alive` readiness probe does not exercise the authenticated path, and the gateway's channel readiness depends on `AllowedCallers`. Tier-3 tests cover the authenticated path, and the only gateway sidecar-channel route is unused under the default `Direct` transport. |
| R2-BH-13 | low | rejected | Cosmetic: test file name and brace style, a gateway-principal assertion that duplicates the domain-side test on the same evaluator, and paragraph length. |
| R2-VG-1 | medium | P2-2 patch | `DaprDomainServiceTestFixtureBase.MapProcessEndpoint` (`src/Hexalith.EventStore.Testing.Integration/DaprDomainServiceTestFixtureBase.cs:355-361`) calls `DomainServiceRequestRouter.ProcessAsync` directly. The shipped harness therefore honors forged `actor:globalAdmin` flags that the SDK host strips. |
| R2-VG-2 | gap | P2-3 patch | No issuer test advances time past `RefreshAfter` or covers the `exp`-versus-`expires_in` clamp; everything uses `TimeProvider.System`. |
| R2-VG-3 | low | D-6 defer | A configured `AllowedPublishers` list is never exercised. No in-repo publisher other than EventStore exists. |
| R2-VG-O1 | high | P2-1 patch | `Oq8PostgresqlFixture.cs:841-871` starts the sample in `Testing` with no `APP_API_TOKEN` and no JWT contract. Its startup validator then throws, so `integration.yml`'s OQ8 production-matrix test fails. |
| R2-VG-O2 | low | carried rejected | Same claim as VG-O2: non-catalog method names. |
| R2-EC-1 | low | P2-4 patch | `GetLifetime` calls `TryGetInt32` on a string-valued `expires_in` (some IdPs, such as Entra v1, send strings). It throws `InvalidOperationException`, which is caught, and every token is discarded. |
| R2-EC-2 | low | carried rejected | Same claim as EC-7: discovery exceptions outside the catch filter. |
| R2-EC-3 | low | rejected | Duplicate of R2-BH-7. |
| R2-EC-4 | low | carried rejected | Same as VG-O2. |
| R2-EC-5 | low | carried rejected | Same as EC-5: namespaced app ids. |
| R2-EC-6 | low | carried rejected | Same as BH-4. |
| R2-EC-7 | low | carried rejected | Same as BH-3. |
| R2-EC-8 | low | carried rejected | Same as BH-13. |
| R2-EC-9 | low | rejected | Dapr input-binding and job callback routes are not classified as sidecar-originated. No in-repo host maps them, and the fix needs a configurable route list. |
| R2-EC-10 | low | rejected | A host that registers `AddEventStoreDomainService` without `UseEventStoreDomainService` skips the inventory. Unsupported composition. |
| R2-EC-11 | low | rejected | Another anonymous handler on a probe path is exempt from the inventory. No host maps one, and the fix adds endpoint classification. |
| R2-EC-12 | low | P2-5 patch (docs) | `security-model.md` lists a missing operation among the 401 cases, but `WorkloadJwtBearerEvents.Forbidden` returns 403 `operation-not-granted`. |
| R2-EC-13 | low | rejected | Duplicate of R2-BH-12 (readiness). |
| R2-EC-14 | low | rejected | `AddEventStoreTrustedEffectWorkloadAssertion` without `AddEventStoreDomainService` leaves `Workload` unset. Undocumented composition; the documented setup pairs them. |
| R2-EC-15 | medium | D-5 defer | Duplicate of R2-BH-9 (hard-coded Keycloak token path). |
| R2-EC-16 | low | carried rejected | Same claim as EC-23: no replay cache. |
| R2-EC-17 | low | carried rejected | Same claim as BH-4: the topic binding is recomputed from the body. |
| R2-V-1 | high | P2-6 patch | Found by post-patch verification, not by a review layer. The OQ8 live test (`integration.yml` gate) fails: the sample denies every EventStore assertion as `assertion-expired`. The OQ8 hosting startup injects a frozen file-backed `TimeProvider`. `JwtWorkloadAssertionIssuer` stamps `iat`/`exp` (and decides cache refresh) from the host `TimeProvider`, and the receiver's evaluator checks `iat` against it too, while JwtBearer lifetime validation uses wall time. Security-token timing is coupled to a business clock. |

### Independent quick review — 2026-12-04

The review compared the Story 5.5 implementation, its saved follow-up, and their current EventStore and Tenants source paths. The original implementation and later accepted changes were retained.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Q-1 | medium | patch | The canonical domain-route inventory required the policy name but not its resolved scheme or workload-operation requirement. Startup and late endpoint checks now verify the resolved definition. |
| Q-2 | medium | patch | Workload JWT validation inherited IdentityModel's trailing-slash audience equivalence. JWT middleware and body-provenance validation now use exact audience spelling. |
| Q-3 | medium | patch | The SDK's query administrator rebuild ran before caller-binding verification. Denial now precedes administrator verification, while valid queries retain the original signed envelope and the rebuilt dispatch envelope. |
| Q-4 | medium | patch | The callback used the raw tenant for binding, actor identity and SignalR. It now resolves the shared canonical tenant and rejects the reserved partition before effects. |
| Q-5 | medium | patch | The token endpoint's headers-only completion ceased applying the client timeout before body consumption. A linked deadline now covers the body and lets queued issuance resume after refusal. |
| Q-6 | low | patch | Event 5521 could log an unbounded wire correlation for an administrator hint. The event now uses the shared diagnostic grammar and request fallback without recording wire domain or message-type fields. |
| Q-7 | medium | patch | The security guide conflated projected bootstrap evidence with Tenants runtime authority. It now describes native stream membership and final observation. |
| Q-8 | medium | patch | The live callback test checked the original ETag actor even when the rejected body named a different actor. It now reads the actual target again after deactivation, including duplicate channel credentials. |

### Resumed quick review

The independent lens reviewed the local follow-up diff against `5c32fa56abe00b6508b7a44e19c50eb025e9b1e5`. The current patches do not introduce the following gaps. Deferred entries remain open and are not acceptance evidence.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QF-1 | medium | defer | R5/R8. The base dispatcher already invoked the SDK administrator verifier for unbound queries. The patch checks a supplied binding before invoking the verifier but does not require one for a legacy query carrying an admin hint. Tenants independently strips the query hint, so the residual concern is other SDK verifier consumers. |
| QF-2 | medium | defer | R5/R8. At base, both the startup inventory and request guard classified canonical routes by raw route pattern. The patch verifies the resolved policy for routes so classified. It does not cover a selected parameterized endpoint handling the same canonical request path. |
| QF-3 | medium | defer | R8/R9. The base MVC formatter binds the callback DTO before provenance verification and does not opt into rejecting duplicate properties. Case normalization and exact binding in the patch do not recover multiplicity lost at deserialization. |
| QF-4 | medium | defer | R5/R8. The base MVC error factory copies formatter error paths and messages into public problem details before callback publisher verification. The patch does not change model binding or the response factory. |
| QF-5 | medium | defer | R5/R8. The unchanged assertion evaluator collapses identical signed caller claims before its single-caller check. The separate bound-token issuer already checks actual claim count. |
| QF-6 | medium | defer | R8. The patch carries the token POST timeout through its response body. The base discovery and signing-key requests use their own HTTP timeout, and cache/metadata gate waits use caller cancellation. They do not share one issuer-owned budget. |
| QF-7 | low | rejected | R5. The legacy read-model bootstrap line predates the follow-up. The later native authority check is independent of projection evidence and the guide now describes that behavior. The stale wording caused no code deviation in this patch and is not used as evidence for runtime authorization. |

### Quick review of the local secret-scan follow-up

Both findings were confirmed in the pre-PR base `5c32fa56abe00b6508b7a44e19c50eb025e9b1e5`. They are follow-up work for the trust boundary, not regressions in the local tooling patch or acceptance evidence for the story.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QS-1 | high | defer | R5/R8. For unenrolled `/process` domains, complete command-source proof is optional. `DomainServiceAdministratorAssertions` restores administrator context based on the request actor and a verifier's membership answer without independently binding that actor to the request. The Tenants command verifier checks current membership, not actor-to-request provenance. This is separate from the query finding QF-1. |
| QS-2 | medium | defer | R8/R9. The workload evaluator preserves signed tenant bindings. `/replay-state` authorizes the operation and checks receiver catalog scope, but does not check whether a supplied signed tenant binding matches the reconstruction request. Operation-only callers and tenant-bound callers are currently evaluated the same way on that route. |

### Quick review of the hosted follow-up — 2026-12-04

The independent lens inspected the original baseline diff and isolated the
follow-up against `5c32fa56abe00b6508b7a44e19c50eb025e9b1e5`. The two
projection findings predate the reviewed follow-up. The two Pact findings
are regressions in BMad skill material, not runtime changes. None is
acceptance evidence for this story.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QH-1 | medium | defer | The Pact provider example in both copies of `contract-testing.md` requires `TEST_ACCESS_TOKEN`, but its CI example never supplies or generates it. The correction belongs in the BMad skill material. |
| QH-2 | medium | defer | Both BMad copies serialize fresh UUIDs into Pact request bodies or matcher examples. Repeated generation on one revision changes the Pact artifact even when the interactions are sorted. |
| QH-3 | medium | defer | R5/R8/R9. The startup validator accepts the generic resource-binding capability, but the built-in authority issuer requires a domain binding that the projection notifier does not send. The configured host starts and skips every notification. The same guard and request shape exist at the pre-PR base. |
| QH-4 | medium | defer | R9. The gateway callback canonicalization in Q-4 does not change the separate publisher. Both publisher overloads still use lowercase-only topic validation on the raw tenant and Direct transport does not reject the reserved partition. The publisher logic is unchanged from the pre-PR base. |
| QH-5a | medium | carried QF-1 defer | The legacy unbound query can still reach the SDK administrator verifier. |
| QH-5b | high | carried QS-1 defer | The command path still lacks mandatory actor binding before administrator verification in unenrolled domains. |
| QH-6 | medium | carried QF-2 defer | A parameterized endpoint can still fall outside the canonical operation classification. |
| QH-7a | medium | carried QF-3 defer | The callback formatter can still collapse duplicate properties before provenance is checked. |
| QH-7b | medium | carried QF-4 defer | The callback can still emit formatter details before publisher verification. |
| QH-8 | medium | carried QF-5 defer | Identical repeated signed caller values are still collapsed before the single-value check. |
| QH-9 | medium | carried QF-6 defer | The token response deadline still does not cover the whole issuance operation. |
| QH-10 | medium | carried QS-2 defer | Domain replay still does not compare a signed tenant binding before reconstruction. |
| QH-11 | medium | verification gate | The follow-up now has hosted runs, but it does not yet have a green required gate. See the hosted verification checkpoint below. |

### Post-merge quick review of PR #420

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QM-1 | medium | intent_gap | R5/R8/R9. The projection callback compares the signed topic to the topic derived from the DTO, and the existing topic test only varies the signed claim. Both subscription configurations share the same callback. The pinned Dapr HTTP path retains the structured CloudEvent's topic separately from the broker topic used internally by the sidecar, so forwarding the envelope's topic alone would not meet the delivery-binding requirement. A change to the pub/sub delivery contract or an explicit decision to use Direct only is needed. |
| QM-2 | medium | patch pending loopback | The `CanBindResources` XML comment still names projection-topic binding as a general capability. PR #420 correctly separates that capability for startup, but the public interface's documentation can still lead SDK consumers to accept a domain-only issuer for projection notifications. Clarify the comment without changing the interface. |
| QM-3a | medium | carried QF-1 defer | The legacy unbound query can still reach the SDK administrator verifier. |
| QM-3b | high | carried QS-1 defer | The command path still lacks mandatory actor binding before administrator verification in unenrolled domains. |
| QM-4 | medium | carried QF-2 defer | A parameterized endpoint can still fall outside the canonical operation classification. |
| QM-5a | medium | carried QF-3 defer | The callback formatter can still collapse duplicate properties before provenance is checked. |
| QM-5b | medium | carried QF-4 defer | The callback can still emit formatter details before publisher verification. |
| QM-6 | medium | carried QF-5 defer | Identical repeated signed caller values are still collapsed before the single-value check. |
| QM-7 | medium | carried QS-2 defer | Domain replay still does not compare a signed tenant binding to the reconstruction tenant. |

Pause for a maintainer decision on QM-1. Retain the merged authentication and
tenant canonicalization changes. Either use the existing Direct transport and
explicitly withdraw PubSub until a supported delivery contract exists, or
preserve PubSub with an approved transition that conveys the broker-derived topic
to the callback. Do not equate envelope attributes or forwarded headers with
independent delivery evidence. If retaining PubSub, require native sidecar
evidence that a matched delivery changes the intended ETag and that a rejected
delivery produces no state change or broadcast. See the pinned [Dapr subscription
runtime](https://github.com/dapr/dapr/blob/v1.18.7/pkg/runtime/subscription/subscription.go#L195-L303)
and [HTTP delivery adapter](https://github.com/dapr/dapr/blob/v1.18.7/pkg/runtime/subscription/postman/http/http.go#L71-L81).

### Direct-only implementation quick review

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QD-1 | medium | patch | The published Gateway build resolves an older package which does not define the new retirement marker. Keep the existing mapping convention and compile the new retirement middleware only against the source Gateway. |
| QD-2 | medium | patch | A package-composed verification host runs CloudEvents middleware before MVC. The retired response must occur after authorization and before that middleware, as in the main host. |
| QD-3 | medium | patch | The nontechnical finite fence has no callback observer and may reject the retired callback before MVC. Place the exact retired endpoint refusal ahead of the fence, without changing its authorization or routing rules. |
| QD-4 | medium | patch | The initial two-process test observed the configured stale subscription and then sent direct app-channel requests. Distinguish that evidence from real broker delivery, and prove the latter with an ordinary stale delivery. |
| QD-5 | medium | patch | The historical distribution proof also checked that group membership was not inherited and that tenant checks still held after process restart. Retain the independent assertions via the existing Development broadcaster while retiring the old transport-specific qualification. |
| QD-6 | low | patch | The new notifier constructor and transport guard use declaration-line braces. Use Allman formatting for those additions. |

### Resumed Direct-only quick review

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QR-1 | medium | bad_plan | Server registration uses `TryAddSingleton` by service type, so a preceding host options validator prevents the built-in PubSub validator from ever being registered. The configured `ValidateOnStart` cannot enforce an absent rule. |
| QR-2 | medium | bad_plan | R5/R8, QM-1. The MVC resource filter runs after `UseCloudEvents`. The mapping convention is a no-op, and the earlier exact-action guard is internal. The provider test uses friend access, so this test does not prove that a package consumer can install the same before-body guard. |
| QR-3 | medium | patch, included in loopback | The manifest's runtime Dapr record continues to generate `EventStore__ProjectionChanges__PubSubName` in Platform composition. The separate `EventStore:Publisher:PubSubName` record owns the domain-event broker. |
| QR-4 | medium | bad_plan | The deleted fault cases exercised two sidecars' state-store reads under both fault modes and persisted version/ETag recovery independent of projection publication. The remaining stale subscription and SignalR restart tests do not exercise those provider failures. |
| QR-5 | medium | verification gate | The current candidate is uncommitted. The evidence records focused Debug checks and an older Gateway 5.8.0 package smoke build, neither of which establishes the Release and hosted checks for this candidate. This is a closure condition, not a defect in the previous local results. |

### Quick recheck of the Direct-only corrections

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QR-6 | medium | patch | R8/R9. The baseline's `AssertConnectionDenialsAsync` did not publish projection notifications. The replacement rejoin proof tests fresh cross-tenant credentials but no longer runs the expired/anonymous, tenantless, malformed, or safe-denial checks. |
| QR-7 | medium | patch | Both network-fault cases check that reads recover, but do not write after restoring the route. Baseline readback of a new version and changed ETag through the second sidecar occurred independently of broker recovery. |
| QR-8 | medium | patch | Replica restart retains the sidecar port, but the test currently creates a fresh Dapr client for its post-restart read. That cannot prove the previously connected client recovers. |
| QR-9 | medium | patch | The TestServer, WebApplicationFactory and native fixtures can all refuse through the pre-CloudEvents guard or finite receiver. The package metadata test does not exercise the MVC filter's behavior independently. |
| QR-10 | low | patch | Legacy component and audience overrides do not affect Direct delivery, but the retained options validator still rejects empty configured values. State that operators can remove the overrides to use their defaults. |
| QR-11 | low | patch | The changed notifier declaration has a same-line brace, contrary to the repository's Allman convention. |

### Quick review after PR #421 merged

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QA-1 | medium | patch | The private native dispatch signature dropped the projection callback parameter, but `NativeDispatchDiagnosticsTests` still binds a five-argument delegate. All five cases failed before their assertions locally and in the PR's blocking CI. Match the retained native signature without changing any assertions. |
| QA-2 | medium | patch | R5/R8, QM-1. The stock and package-composed gateway can apply the global limiter before retiring the callback. With the verified sidecar quota exhausted, the package host returned `429` instead of empty `404`. Exempt only the exact retired action from rate limiting, retaining channel authorization and quota enforcement for active callbacks. |
| QA-3 | medium | patch | QR-2. The upgrade sample omitted `UseEventStoreHttpHostSecurity()`, which the startup inventory from `AddEventStore()` requires. The package-composition test now keeps that inventory enabled and follows the documented order. |
| QA-4 | medium | defer | The previous retired-transport qualification compared a real projection query and its strong ETag across two product gateways. Current evidence proves only single-gateway Direct query readback and separate two-sidecar persistence. A supported multi-replica composition proof belongs to distribution qualification (Story 2.13), outside the approved Direct-only trust-boundary change. |
| QA-5 | medium | patch | QR-4. The outage fixture requested cancellation at two seconds but accepted failures up to its five-second harness deadline. Keep the two-second budget and assert completion with an explicit 500 ms scheduling allowance. |
| QA-6 | low | patch | New or changed test declarations added same-line opening braces in the options, ETag, and notifier suites. Apply the repository's Allman convention to those declarations only. |

### Resumed post-merge quick review

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QB-1 | medium | patch | R8 and QM-1. Global limiter cache keys did not distinguish an exemption from an ordinary consumer partition. Both chains now separate exemptions from caller-derived identities. |
| QB-2 | medium | patch | R5/R8. The package limiter test covered missing credentials but not conflicts. The exact retired action now selects only channel authentication, avoiding bearer audit body parsing. The package and gateway tests check both conflict types, the anonymous quota, and unchanged freshness. |
| QB-3 | medium | patch | The outage test verified the new persisted version only through the second sidecar. It now independently reads the new version through both sidecars and compares the ETags. This is state-store evidence, not gateway query parity. |
| QB-4 | low | patch | New conditional blocks in the options, ETag, and notifier tests used same-line braces. The touched blocks now follow Allman style. |

### Gateway correction closure review

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QC-1 | medium | patch | R5/R8, QR-2. The existing gateway composition and provider checks call the public guard from friend assemblies. Add a non-friend build to the existing Gateway package consumer probe so a public API regression fails the package gate. |
| QC-2 | medium | patch | R5/R8, QB-2. Both conflict cases check a fake ETag actor in the gateway tests. Extend the real native-sidecar denial matrix to cover both conflicts and verify unchanged freshness after actor deactivation and readback. |
| QC-3 | low | patch | The changed tenant and consumer limiter declarations retained same-line opening braces. Bring both touched declarations into Allman style without changing limiter logic. |

### Final closure quick review — 2026-12-06

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| QCL-1 | high | carried QS-1 defer | carried — Same location and claim as `QS-1` (`deferred-work.md`); unenrolled `/process` domains still rebuild administrator context without mandatory complete-source actor binding. |
| QCL-2 | medium | carried QF-1 defer | carried — Same location and claim as `QF-1` (`deferred-work.md`); legacy unbound queries can still reach the SDK administrator verifier. |
| QCL-3 | medium | carried QF-2 defer | carried — Same location and claim as `QF-2` (`deferred-work.md`); canonical classification still inspects only `endpoint.RoutePattern.RawText`. |
| QCL-4 | medium | carried QS-2 defer | carried — Same location and claim as `QS-2` (`deferred-work.md`); `/replay-state` does not compare signed `eventstore:bound-tenant` against `request.TenantId`. |
| QCL-5 | medium | carried QF-5 defer / defer | carried — `azp` deduplication at `WorkloadAssertionEvaluator.cs:57-68` matches `QF-5`. The `iat`/`exp` `.Distinct()` check at lines 156–163 is also pre-existing at `c1faa0bf` (unchanged in the diff) and is appended to `deferred-work.md`. |
| QCL-6 | medium | defer | `ConfigureJwtBearerOptions.cs:40-51`, `ForwardedOwnerQueryCaller.cs:31-58`, `QueriesController.cs:177-184`, and `WorkloadJwtBearerEvents.cs:159-166` were introduced by separate commits `1ab34bba5` and `5d0d45230` (not Story 5.5). Deferred to `deferred-work.md` for `JwtBearerEvents` 503/telemetry parity and whitespace-only bearer trimming on the forwarded owner-query scheme. |
| QCL-7 | false | rejected | `PR #425` explicitly documented `cedd56d543c24930805385d320f04f148c41ee46` as the integrated gateway boundary under review, the sole maintainer merged both `PR #425` and `PR #428`, and all seven required checks passed on exact `main` commit `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969`. No code defect. |
| QCL-8 | low | rejected | Plan-file length and tracking metadata name no code defect; `deferred-work.md` hygiene is already logged at line 7224, and `workflow_checkpoint` is updated at Step 5 closeout. |
| QCL-9 | low | rejected | `DaprProjectionChangeNotifier.cs:40-54` preserved the pre-existing primary constructor's null-check behavior from `c1faa0bf`; DI supplies non-null services (`daprClient` and `provenanceIssuer` are retained compatibility parameters), and fixing would add new guards. |
| QCL-10 | false | rejected | `ProviderVerificationHost.cs:101-112, 314` is a Pact test host that intentionally strips `IHostedService`; the line 105 comment scopes `UseRetiredProjectionNotificationRefusal()` middleware ordering, while full documented package composition with `UseEventStoreHttpHostSecurity()` and startup inventory is verified in `ProjectionSubscriptionMetadataTests.cs`. |
| QCL-11 | low | rejected | `ConfigureJwtBearerOptions.cs:23,26` is from unrelated commit `1ab34bba5`; `ProjectionChangeNotifierOptionsTests.cs:50,95` and `ETagActorIntegrationTests.cs:307,314,337` are object/collection initializers that build with zero warnings under `.editorconfig` and `-warnaserror` in CI run `47647103127`. |

## Plan Change Log

- Review loop 3 — QR-1 and QR-2 exposed startup and package-composition gaps in the Direct-only withdrawal. QR-3 removes the stale runtime binding with the rest of the migration. QR-4 restores independent provider assertions. QR-5 keeps candidate Release and hosted checks distinct. KEEP the verified Direct command-to-scoped-hint and persisted readback path, authenticated stale delivery refusal, public controller and DTO signatures, unrelated domain-event pub/sub, Redis backplane availability, and the existing branch and working-tree changes. No pre-existing changes were reverted.

## Design Notes

Intent gap resolved: use the existing trusted JWT issuer. Irreversibles: none. Footprint: shared auth API, hosts, transports, tests, and Tenants. `APP_API_TOKEN` proves only the sidecar channel.

Every internal caller is a workload with its own assertion. That includes EventStore calling domain services, and domain services submitting trusted effects to EventStore.
- **Symmetric mode:** the shared Development key signs each assertion with the exact audience, operation and bindings.
- **Authority mode:** each (audience, operation) gets its own client-credentials token, selected by scopes. Tokens are never broadened.
- **Projection provenance:** follows the 2026-10-07 owner decision.
- **Human global-administrator bootstrap:** a delegated human credential in every mode; never an app-id grant.

## Verification

**Direct-only follow-up checks:** Use `run-with-temp` for fresh Debug source-reference builds and xUnit assembly invocations. Build Server.Tests, Server.LiveSidecar.Tests, and IntegrationTests. Run the exact modified Server test classes for notifier/options, ETag/callback and metadata, catalog and admission protection, plus the affected live sidecar test with the repository-pinned runtime when available. Run affected Tier-3 tests on a suitable local topology where supported. Run `git diff --check`. The current main SHA evidence below is historical and cannot substitute for these checks.

**Commands:**
`dotnet test` hangs in this repository. Build first, then run each test assembly directly: `dotnet tests/<Project>/bin/Release/net10.0/<Project>.dll [-class <FullName>]`.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj --configuration Release` — expected: route/pipeline gates pass.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Release` — expected: credential/callback/wire tests pass.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` — expected: succeeds without warnings.
- AppHost.Tests (`AppHostTrustBoundaryModelTests`, `AppHostAuthenticationModelTests`, `AspireSecurityResourceNamingTests`) and QueryRouting.Tests — expected: pass.
- Tenants, from `references/Hexalith.Tenants`: `dotnet build tests/<Project>/<Project>.csproj -c Debug -p:UseHexalithProjectReferences=true`, then run Tenants.Server.Tests and the IntegrationTests classes `CommandApiRuntimeIntegrationTests` and `DomainServiceEndpointsTests`. Expected: pass, apart from the pre-existing reserved-extension test listed in the Spec Change Log.


### Resumed implementation verification — 2026-11-13

Starting revision: `69b244d9cfb0e5fc077e324fe9c2a9cae7d026dc`. The original
`baseline_commit` is preserved. All 25 pending Group A/B patches are implemented;
Groups C/D remain unchanged. No submodule content was changed.

- `aspire start`, `aspire wait security --timeout 30`, and `aspire describe`, each
  targeting `src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj`
  with `--non-interactive`: healthy baseline, including Keycloak. `aspire stop`
  against the same target completed before builds.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1`: passed,
  zero warnings/errors. Current test assemblies target `net11.0`.
- Debug source-reference builds use `-p:UseHexalithProjectReferences=true -m:1`.
  Run each built test assembly directly with `dotnet <assembly>`, using single-dash
  `-class` filters for focused classes. DomainService full suite: 1,402 passed,
  one existing live-sidecar skip; final boundary classes: 115/115 in both Debug
  and Release. Server focused authentication/issuer/callback/outbound classes:
  201/201 in both configurations. Release AppHost security model classes: 17/17;
  QueryRouting: 15/15; ServiceDefaults: 157/157; SignalR: 64/64.
- Full Server suite: 8,075 passed, 25 skipped, one fixture checksum failure.
  That failure reproduced at the starting revision before compatibility code ran.
  A fresh isolated restore of the same pinned `Hexalith.Tenants.Contracts` 7.0.0
  from the configured nuget.org feed matched the pinned SHA-256
  `e21f5ac7b5f332f1921f70a249ab2032b9978d56ffdd6641a0a4b94d04850bdc`;
  the shared-cache and original test-output archive instead hashed to
  `81a33bb7562507004d4dfb8da2365cdea1fb874ff53798787bff110c0d9573ef`.
  Materializing the clean fixture through the existing
  `CopyPublishedTenantQuerySelectorFixture` target made all 3 fixture-class tests
  pass. No tracked pin or shared cache was changed. A normal rebuild can copy
  the stale shared-cache fixture again; use an isolated same-version restore.
- Actual Sample startup with `EventStore:SampleFaults:MalformedProjectResponse=true`:
  `/alive` returned 200, anonymous `/faults/project-hit-count` returned 401.
- Tenants source-reference Server build: zero warnings/errors; full suite:
  1,875/1,875. Ordinary integration command, from `references/Hexalith.Tenants`,
  `dotnet build tests/Hexalith.Tenants.IntegrationTests/Hexalith.Tenants.IntegrationTests.csproj -c Debug -p:UseHexalithProjectReferences=true -m:1`,
  remains blocked before tests by CS0618 in generated
  `Hexalith.Tenants.UI.Composition.CreateTenantCommand.CommandForm.g.razor.cs(550,68)`:
  `'EditContext.Validate()' is obsolete: 'Validate is obsolete. Use ValidateAsync instead.'`
  The gate was preserved. An isolated project importing the owning build/package
  configuration and linking the original backend tests and their 26-file source
  closure built without warnings/errors; `CommandApiRuntimeIntegrationTests`
  and `DomainServiceEndpointsTests` passed 200/200. No warning suppression,
  dependency updates, or Tenants edits were used.

Matrix audit against passing Release suites:

| Approved matrix row | Executed coverage |
| --- | --- |
| Internal invocation | `ValidWorkloadAssertion_ProcessesTheCommand`, `WorkloadPrincipal_IsRebuiltMinimal`, issuer scoped-token tests |
| Header forgery | DomainService and gateway invalid-credential theories; administrator rebuild and verifier-timeout tests assert zero domain work |
| Route override | `HostOverrides_MustCarryTheSdkPolicy`, `TopicMarkedCanonicalOverride_StillRequiresTheCatalogOperationPolicy`, inventory/startup tests |
| Projection callback | `CrossProcessPath_UnprovenCallback_LeavesFreshnessUnchanged`, verifier-unavailable case, both real-publisher round trips |

The Keycloak AppHost baseline establishes resource health, not a new live
workload-scope exchange or topology-parity qualification. Previously recorded
deferrals remain in force.


### Saved checkpoint — 2026-11-13

Stopped at the user's explicit request. Implementation and matrix verification
are complete; independent Step 4 review has **not started**. Keep story and
sprint status `in-progress` until the remaining workflow is completed.

Resume at the rendered `step-04-review.md` under
`_bmad/render/bmad-build/eventstore-5ec6a32020fe/70d85eb25b5f587c9387/`.
Use the current files and the preserved original baseline; do not reimplement
completed tasks. This run started at
`69b244d9cfb0e5fc077e324fe9c2a9cae7d026dc` and changed 17 implementation/test
files plus this spec. No commits, staging, pushes, or submodule edits were made.

The full original-baseline diff was saved at
`/tmp/bmad-5-5-diff-audit-8dy9lob8/baseline-to-working-tree.diff`
(238,302,404 bytes; SHA-256
`2eac6e8943ebcf67dac336eee022b9c72efc486a934e11a0fd974d25a94bbfa7`).
It includes months of unrelated history. The separate current-run diff is
`/tmp/bmad-5-5-diff-audit-8dy9lob8/current-run.diff`. These snapshots precede this
checkpoint and must be regenerated before review. Use `--submodule=short` when
creating the full diff; the default submodule history rendering encounters an
unavailable historical submodule object. Do not fetch or initialize nested
submodules to render it.

Detailed commands and results remain at `/tmp/story-5-5-validation-report.md`;
the durable summary and matrix mapping are immediately above. The temporary
focused Tenants runner is
`/tmp/story-5-5-tenants-focused-vjujk3cc/Hexalith.Tenants.IntegrationTests.csproj`,
with its original-source closure in `source-manifest.txt`. Preserve the ordinary
Tenants integration CS0618 blocker and the shared-cache fixture caveat when
reporting verification. No reviewer agents or owned AppHost processes remain
running.


### Independent review verification — 2026-12-04

Base commit: `5c32fa56abe00b6508b7a44e19c50eb025e9b1e5`. The review patches are local and uncommitted. The required hosted [build-and-test job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47400106433/job/145276128514) failed on the base commit at its blocking-tests step. The [Tenants source-mode job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47400106433/job/145276128900) and [live-sidecar job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47400106120/job/145276290320) passed on that commit. None is evidence for an uncommitted patch. Required CI on the review changes and maintainer PR approval remain pending.

- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1` passed after the final patches, with zero warnings and errors.
- Direct xUnit execution used `dotnet tests/<Project>/bin/Release/net11.0/<Project>.dll`. DomainService's full pre-patch run passed 1,631 with 9 skips. The post-patch `-class Hexalith.EventStore.DomainService.Tests.DomainServiceTrustBoundaryTests -class Hexalith.EventStore.DomainService.Tests.DomainServiceTrustedEffectAssertionHandlerTests` selection passed 127/127, including wrong audience, replaced policy, zero-work query denial and safe correlation checks.
- AppHost's three security-model classes in the verification plan passed 18/18. The exploratory whole AppHost run is not evidence because a rebuild overlapped its assembly-identity snapshot tests. ServiceDefaults passed 160/160, SignalR 69/69, QueryRouting 17/17, Admin Server 868 passed with 13 skips, Admin Server Host 70/70, and test-fixture integration 72/72. EventStore integration readiness and serialization classes passed 13/13.
- On the real AppHost topology, `-class Hexalith.EventStore.IntegrationTests.ContractTests.KeycloakAuthenticationTests` passed 9/9 with the review patches. This run checked events persisted in separate tenant partitions and checked that a denied cross-tenant submission left no event.
- From `references/Hexalith.Tenants`, `dotnet build tests/<Project>/<Project>.csproj -c Debug -p:UseHexalithProjectReferences=true -m:1` succeeded for Server.Tests and IntegrationTests. Running their `bin/Debug/net11.0` assemblies directly yielded 1,971/1,971 for Server and 205/205 for the `CommandApiRuntimeIntegrationTests` and `DomainServiceEndpointsTests` classes. The IntegrationTests build reported five existing Aspire obsolescence warnings, not the previously recorded CS0618 error.
- The tracked-content secret scanner failed on the current checkout and again when run with `-method Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` against a temporary archive of the exact base commit. Both scans reported existing checked-in BMad tooling paths. No scanner rule was suppressed or changed.
- The final gateway selection ran `DaprInternalAuthenticationHandlerTests`, `JwtWorkloadAssertionIssuerTests`, `ProductionAuthorityAuthenticationTests`, `ETagActorIntegrationTests` and `ProjectionChangedNotificationValidatorTests` using their fully qualified `-class` filters. All 177 passed, including the corrected mixed-case model validation, reserved-tenant refusal, and bounded issuer body deadline.
- The full Server run before the last validator fix finished with 8,964 passed, 25 skipped and 4 failures. The validator failure was fixed and rerun in the final gateway selection. The two ABI fixture-path failures came from overlapping the isolated fixture check: the broad run read its scratch cache path after cleanup. After verifying the published archive checksum, `dotnet msbuild tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -t:CopyPublishedTenantQuerySelectorFixture -p:Configuration=Release -p:NuGetPackageRoot=<isolated-feed-root>` followed by `-class Hexalith.EventStore.Server.Tests.Routing.PublishedTenantQuerySelectorAbiTests` passed 3/3 within that isolated job. The normal generated fixture path was restored and the shared package cache was unchanged. The base-commit secret scanner failure still blocks the broad gate.
- The native Dapr selection used `EVENTSTORE_DAPR_RUNTIME_PROFILE=original` with the repository-pinned `EVENTSTORE_ROUTE_CATALOG_DAPRD` and `EVENTSTORE_ROUTE_CATALOG_DAPR_CLI`, and isolated placement and scheduler ports via `EVENTSTORE_TEST_PLACEMENT_PORT` and `EVENTSTORE_TEST_SCHEDULER_PORT`. `dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -preEnumerateTheories -id 816ee8b3d9447d1ab608ec22fea70581cca0bd147ab279938d8785c5a853e8a6` passed 1/1. This case checks all six callback denials against the actual target actor after deactivation and observes a valid notification persist its ETag. Default-port attempts timed out on the first actor read before exercising the boundary. The owned control plane and Redis were stopped.

The approved matrix is covered by passing domain-service, gateway and live-sidecar tests. The known topology and deployment deferrals are unchanged. Keep this plan in review until the blocking test gate is green on the patch commit and a maintainer approves the PR.

### Resumed review verification

The independent lens reviewed the uncommitted follow-up against
`5c32fa56abe00b6508b7a44e19c50eb025e9b1e5`. No runtime or test sources changed on
this pass. The focused suites were rerun against the existing post-patch Release
assemblies. The blocking scanner failed on both the working tree and the exact
base archive, reporting the same 62 lines in tracked BMad tooling. No scanner
rules changed. The plan stays `in-review`, with no commit or hosted checks
created on this pass.

```bash
run-with-temp dotnet tests/Hexalith.EventStore.DomainService.Tests/bin/Release/net11.0/Hexalith.EventStore.DomainService.Tests.dll \
  -class Hexalith.EventStore.DomainService.Tests.DomainServiceTrustBoundaryTests \
  -class Hexalith.EventStore.DomainService.Tests.DomainServiceTrustedEffectAssertionHandlerTests
# 127 passed, 0 failed, 0 skipped

run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll \
  -class Hexalith.EventStore.Server.Tests.Authentication.DaprInternalAuthenticationHandlerTests \
  -class Hexalith.EventStore.Server.Tests.Authentication.JwtWorkloadAssertionIssuerTests \
  -class Hexalith.EventStore.Server.Tests.Authentication.ProductionAuthorityAuthenticationTests \
  -class Hexalith.EventStore.Server.Tests.Integration.ETagActorIntegrationTests \
  -class Hexalith.EventStore.Server.Tests.Validation.ProjectionChangedNotificationValidatorTests
# 177 passed, 0 failed, 0 skipped

run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll \
  -method Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets
# 1 failed, exit 1. Same result in an isolated git archive with a base-only index.
```

### Post-merge verification — 2026-12-04

[PR #419](https://github.com/Hexalith/Hexalith.EventStore/pull/419) merged the
review fixes into `main` at `42c78b728fe6aa76d49e21b530e7f95e99c8e858`.
Rerunning the three commands above with the existing Release assemblies on
that checkout produced 127 DomainService passes and 177 gateway passes with
no failures or skips in either selection. The tracked-content scan failed
again (1 failed, exit 1), with 31 distinct path-and-line pairs across 18 BMad
tooling files. Neither those files nor the scanner changed between the saved
base and the merge commit.

Keep the story `in-review`. The maintainer merge is recorded, but the required
[build-and-test job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47415447482/job/145329811078)
and [live-sidecar job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47415446408/job/145329805999)
on the merge SHA had not completed at this checkpoint, and the local blocking
scan remains red. No runtime, test, or scanner changes were made on this pass.

### Secret scan follow-up

The 31 path-and-line pairs above appeared in each of two tracked BMad trees.
The local fix updates both copies to use runtime test data, injected credentials,
and clearer non-credential names. No scanner code, rules, or exclusions changed.

```bash
run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll \
  -class Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests
# 316 passed, 0 failed, 0 skipped, including the full tracked-content scan.
```

The [build-and-test job on the merge SHA](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47415447482/job/145329811078)
subsequently failed. The local fix has no hosted CI result yet. Story status
remains `in-review` pending green required checks on the fix revision.

### Current review checkpoint — 2026-12-04

Local verification checked `1388633e2eb1f459ea6478bcd6311fbdc5aba09f` using the existing Release assemblies. Runtime, test and build inputs did not change between the merge SHA and this tooling follow-up. Both commands exited 0:

```bash
run-with-temp dotnet tests/Hexalith.EventStore.DomainService.Tests/bin/Release/net11.0/Hexalith.EventStore.DomainService.Tests.dll \
  -class Hexalith.EventStore.DomainService.Tests.DomainServiceTrustBoundaryTests \
  -class Hexalith.EventStore.DomainService.Tests.DomainServiceTrustedEffectAssertionHandlerTests
# 127 passed, 0 failed, 0 skipped

run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll \
  -class Hexalith.EventStore.Server.Tests.Authentication.DaprInternalAuthenticationHandlerTests \
  -class Hexalith.EventStore.Server.Tests.Authentication.JwtWorkloadAssertionIssuerTests \
  -class Hexalith.EventStore.Server.Tests.Authentication.ProductionAuthorityAuthenticationTests \
  -class Hexalith.EventStore.Server.Tests.Integration.ETagActorIntegrationTests \
  -class Hexalith.EventStore.Server.Tests.Validation.ProjectionChangedNotificationValidatorTests \
  -class Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests
# 493 passed, 0 failed, 0 skipped
```

The [blocking CI run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47415447482) on merge revision `42c78b728fe6aa76d49e21b530e7f95e99c8e858` reported 8,968 passed, one failed and 25 not executed in the Server.Tests artifact. The sole recorded failure was `TrackedReusableContent_DoesNotContainUsableSecrets`. [Live-sidecar](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47415446408/job/145329805999) and [Tenants source mode](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47415447482/job/145329810594) passed on that merge SHA.

`gh run list -R Hexalith/Hexalith.EventStore --commit 1388633e2eb1f459ea6478bcd6311fbdc5aba09f --json databaseId,status,conclusion,url,workflowName` returned no runs. The follow-up is still local and the new review findings remain open. The story stays `in-review`.

### Hosted follow-up verification — 2026-12-04

The same `gh run list` command now finds hosted runs on
`1388633e2eb1f459ea6478bcd6311fbdc5aba09f`. `gh run view <run-id> -R Hexalith/Hexalith.EventStore --json jobs` verified that
[Tenants source mode](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47439046882/job/145411628290)
passed, while required
[build-and-test](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47439046882/job/145411629079)
and [live-sidecar](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47439046503/job/145411632118)
were still running. The
[Phase 4 gate risk matrix](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47439046429)
and [Payload Protection](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47439046350)
workflows failed. Neither is listed as a required main-branch check by
`gh api repos/Hexalith/Hexalith.EventStore/rules/branches/main`.

The two focused commands at the preceding checkpoint were rerun with the
existing Release assemblies: 127 DomainService and 493 Server tests passed,
with zero failures or skips. After the review notes were written, this
standalone tracked-content scan also passed 1/1:

```bash
run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll \
  -method Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets
```

The quick review added four deferred items and carried forward the prior
findings without duplicating them in the ledger. Runtime and test code were
unchanged. Keep the plan and ticket `in-review` pending the required hosted
verification and review disposition. No commit was created.

### QH-1 through QH-4 fixes — 2026-12-04

The four new findings are fixed in the working tree based on
`1388633e2eb1f459ea6478bcd6311fbdc5aba09f`. The built-in JWT issuer's
projection-specific startup check leaves its domain binding support unchanged.
Both notifier overloads validate and canonicalize the public tenant before
publication, ETag regeneration, or broadcast. The two BMad copies now inject
the provider credential in CI and keep runtime values out of the Pact fixture.

The repository-pinned Debug build used source references and wrote artifacts
beneath the tracked-file test view in `run-with-temp`. It passed with zero
warnings and errors. The test executable ran against that view using the
owning repository's read-only index for the tracked-content scan:

```bash
dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj \
  -c Debug -m:1 --artifacts-path "$repo_view/artifacts" -p:UseHexalithProjectReferences=true
env GIT_DIR="$git_dir" GIT_WORK_TREE="$repo_view" \
  dotnet "$repo_view/artifacts/bin/Hexalith.EventStore.Server.Tests/debug/Hexalith.EventStore.Server.Tests.dll" \
  -class Hexalith.EventStore.Server.Tests.Configuration.ProjectionChangeNotifierOptionsTests \
  -class Hexalith.EventStore.Server.Tests.Projections.DaprProjectionChangeNotifierTests \
  -class Hexalith.EventStore.Server.Tests.Projections.DaprProjectionChangeNotifierSignalRTests \
  -class Hexalith.EventStore.Server.Tests.Projections.DaprProjectionChangeNotifierLeaseTests \
  -class Hexalith.EventStore.Server.Tests.Integration.ETagActorIntegrationTests \
  -class Hexalith.EventStore.Server.Tests.Authentication.JwtWorkloadAssertionIssuerTests \
  -class Hexalith.EventStore.Server.Tests.Security.SecretsProtectionTests
# 462 passed, 0 failed, 0 skipped
```

An isolated Pact JS 17.1.4 smoke job extracted the values from the examples,
compared the two BMad copies, generated byte-identical contracts on two runs,
and verified the contract against a loopback test provider using runtime
credentials and provider-state input. The story remains `in-review`. The
working-tree fixes have no commit or hosted checks.

### Fresh post-merge verification — PR #420

[PR #420](https://github.com/Hexalith/Hexalith.EventStore/pull/420) merged at
`c1faa0bf14cf189b24453d50611c8613e58be545`. Both Debug source-reference builds
reported zero warnings and zero errors. The test job ran under `run-with-temp`
with a tracked-file view created by `git archive --format=tar HEAD` and the
owning repository's index used read-only. The decisive commands were:

```bash
domain=Hexalith.EventStore.DomainService.Tests
server=Hexalith.EventStore.Server.Tests
for project in "$domain" "$server"; do
  dotnet build "tests/$project/$project.csproj" -c Debug -m:1 \
    --artifacts-path "$repo_view/artifacts" -p:UseHexalithProjectReferences=true --verbosity quiet
done
env GIT_DIR="$git_dir" GIT_WORK_TREE="$repo_view" \
  dotnet "$repo_view/artifacts/bin/$domain/debug/$domain.dll" \
  -class "$domain.DomainServiceTrustBoundaryTests" \
  -class "$domain.DomainServiceTrustedEffectAssertionHandlerTests"
# 127 passed, 0 failed, 0 skipped
env GIT_DIR="$git_dir" GIT_WORK_TREE="$repo_view" \
  dotnet "$repo_view/artifacts/bin/$server/debug/$server.dll" \
  -class "$server.Authentication.DaprInternalAuthenticationHandlerTests" \
  -class "$server.Authentication.JwtWorkloadAssertionIssuerTests" \
  -class "$server.Authentication.ProductionAuthorityAuthenticationTests" \
  -class "$server.Configuration.ProjectionChangeNotifierOptionsTests" \
  -class "$server.Integration.ETagActorIntegrationTests" \
  -class "$server.Projections.DaprProjectionChangeNotifierTests" \
  -class "$server.Projections.DaprProjectionChangeNotifierSignalRTests" \
  -class "$server.Projections.DaprProjectionChangeNotifierLeaseTests" \
  -class "$server.Validation.ProjectionChangedNotificationValidatorTests" \
  -class "$server.Security.SecretsProtectionTests"
# 552 passed, 0 failed, 0 skipped
```

`gh api repos/Hexalith/Hexalith.EventStore/commits/c1faa0bf14cf189b24453d50611c8613e58be545/check-runs --paginate`
showed [Tenants source mode](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555906/job/145423902467)
passed at the checkpoint. [Build and test](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555906/job/145423902830),
[live sidecar](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555364/job/145424042801),
and [CodeQL](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555668/job/145423752103)
were still running. Neither local pass establishes broker-topic binding. Keep
the story in review until the delivery-contract decision and required gates
are resolved. No runtime, test, or configuration sources changed in this pass.

### Direct-only follow-up verification

The approved withdrawal and independent quick-review patches are local changes
on base `c1faa0bf14cf189b24453d50611c8613e58be545`. No candidate commit was
created, so no hosted check is evidence for this change.

```bash
project=Hexalith.EventStore.Server.Tests
dotnet build "tests/$project/$project.csproj" -c Debug -m:1 \
  --artifacts-path "$view/artifacts" -p:UseHexalithProjectReferences=true --verbosity quiet
env GIT_DIR="$git_dir" GIT_WORK_TREE="$view" dotnet "$view/artifacts/bin/$project/debug/$project.dll" \
  -class "$project.Authentication.DaprInternalAuthenticationHandlerTests" \
  -class "$project.Authentication.JwtWorkloadAssertionIssuerTests" \
  -class "$project.Configuration.ProjectionChangeNotifierOptionsTests" \
  -class "$project.Controllers.ProjectionSubscriptionMetadataTests" \
  -class "$project.Integration.ETagActorIntegrationTests" \
  -class "$project.Projections.DaprProjectionChangeNotifierTests" \
  -class "$project.Projections.DaprProjectionChangeNotifierSignalRTests" \
  -class "$project.Projections.DaprProjectionChangeNotifierLeaseTests" \
  -class "$project.Routing.DevelopmentDaprCallbackReceiverTests" \
  -class "$project.Routing.DaprCallbackActivationBindingTests" \
  -class "$project.Routing.LegacyTechnicalObserverEnrollmentTests" \
  -class "$project.Routing.CatalogRemoteAdapterCancellationTests" \
  -class "$project.Validation.ProjectionChangedNotificationValidatorTests" \
  -class "$project.Security.SecretsProtectionTests"
# 554 passed, 0 failed, 0 skipped after review patches
dotnet build src/Hexalith.EventStore/Hexalith.EventStore.csproj -c Debug -m:1 \
  --artifacts-path "$TMPDIR/published" \
  -p:HexalithUsePublishedSdkForHostedTests=true -p:UseHexalithProjectReferences=false --verbosity quiet
# 0 warnings and 0 errors. Assets resolve Hexalith.EventStore.Gateway/5.8.0 as a package.
```

Both commands ran under `run-with-temp`. The same Debug source-reference build
and direct xUnit invocation for the DomainService trust-boundary and trusted-effect
handler classes passed 127/127. The edited real-Kestrel provider verification
passed 13/13. `git diff --check` and
`jq empty module/hexalith.module-manifest.v2.json docs/brownfield/project-parts.json` passed.

- `dotnet "$artifacts/bin/Hexalith.EventStore.Server.LiveSidecar.Tests/debug/Hexalith.EventStore.Server.LiveSidecar.Tests.dll" -class Hexalith.EventStore.Server.LiveSidecar.Tests.Integration.NativeActorCatalogLiveTests` passed 9/9 using `EVENTSTORE_DAPR_RUNTIME_PROFILE=original`, the runtime-lock Dapr 1.18.7 and CLI, and isolated placement, scheduler, and Redis. This verifies Direct ETag mutation and persisted readback plus the retired callback's no-effect behavior.
- `dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net11.0/Hexalith.EventStore.IntegrationTests.dll -class Hexalith.EventStore.IntegrationTests.Helpers.DaprInvocationReadinessProbeTests` passed 12/12 after a clean Debug source-reference build. In the isolated Dapr 1.18.7 and Redis namespace, the same assembly with `-class Hexalith.EventStore.IntegrationTests.ContractTests.SignalRDaprDistributionRuntimeProofTests` passed 2/2 after review. An actual stale broker delivery returned a non-retryable 404 on both sidecars, with no ETag or SignalR change. A separate local hub restart proved fresh joins and tenant authorization with the existing Development broadcaster.
- The initial composed command proof exited 1 in `AspireContractTestFixture.InitializeAsync` after 187.389 seconds. The writer-protocol readiness check received 503 because the local route catalog was `configuration-missing`. No command was submitted. The qualified-fixture rerun below supersedes this result without relaxing readiness.

The withdrawal is a deployment behavior change. The old enum, DTOs, action
signature, and constructor signatures remain available, but operators must set
Direct and remove stale projection subscriptions before adopting the change.
Apply the repository's compatibility and release approval rules before shipping.
Keep the story in review until candidate hosted checks and maintainer PR
approval or merge are recorded.

### Composed Direct verification with the owned catalog

The test now uses the existing private Aspire gateway and Counter topology in
its own serial xUnit collection. That fixture commits an independently bound
Development route catalog and activates the writer protocol through the existing
admin endpoint. Separate fixtures prevent another Counter test's asynchronous
hint from satisfying this one. SignalR uses the fixture's private certificate
with chain and hostname checks, and command status uses the accepted message ID
and explicit tenant header. No application, route catalog, or authorization gate
changed in this follow-up.

In a disposable `run-with-temp` source copy using Dapr 1.19.1 and the existing
private fixture infrastructure:

```bash
project=Hexalith.EventStore.IntegrationTests
dotnet build "tests/$project/$project.csproj" -c Debug -m:1 \
  -p:UseHexalithProjectReferences=true --verbosity quiet
assembly="tests/$project/bin/Debug/net11.0/$project.dll"
dotnet "$assembly" \
  -method "$project.ContractTests.SignalRDaprProjectionDispatchProofTests.IncrementCounter_DirectNotification_EmitsScopedHintWithPersistedReadback" \
  -method "$project.ContractTests.PubSubDeliveryProofTests.PubSubDelivery_CommandPublished_SubscriberReceivesCloudEvent"
dotnet "$assembly" -class "$project.Security.PrivateAuthenticationInfrastructureTests"
```

The build reported zero warnings and errors. The two composed tests passed in
45.944 seconds, and all three private-infrastructure tests passed. The Direct
proof observes a completed command, a scoped SignalR hint sent only to its
authorized tenant, and a persisted projection query with a strong ETag. The
other composed test verifies ordinary domain-event pub/sub still delivers the
persisted event. No candidate commit was created.

### Direct-only review corrections verification

Local candidate changes on base `fdbb5514c82eab439637e5698df64b088672d4d3`.
The focused jobs ran under `run-with-temp` against a disposable copy of the
revised source. The build command for each test project was:

```bash
dotnet build "tests/$project/$project.csproj" -c Debug -m:1 \
  -p:UseHexalithProjectReferences=true --verbosity quiet
dotnet "tests/$project/bin/Debug/net11.0/$project.dll" -class "$project.$class"
```

- Server.Tests passed 560/560 without skips using the class filters in
  **Direct-only follow-up verification**, plus
  `Authentication.ProductionAuthorityAuthenticationTests`. This selection
  checks the earlier host validator, actual CloudEvents middleware, exact
  callback authorization, Direct effects, and tracked-content secret scan.
- DomainService.Tests passed 127/127 without skips under
  `DomainServiceTrustBoundaryTests` and `DomainServiceTrustedEffectAssertionHandlerTests`.
- ProviderVerification.Tests passed 13/13 without skips under
  `RealKestrelPactTests`. Server.LiveSidecar.Tests passed 9/9 without skips under
  `Integration.NativeActorCatalogLiveTests` with the runtime-lock Dapr 1.18.7
  binary and CLI. The initial native run from a source copy without Git metadata
  stopped at the writer's source-revision check. The passing rerun used a
  disposable Git checkout and kept that check intact.
- IntegrationTests passed 15/15 without skips under
  `Helpers.DaprInvocationReadinessProbeTests` and `Security.PrivateAuthenticationInfrastructureTests`.
  `ContractTests.SignalRDaprDistributionRuntimeProofTests` passed 5/5 on the
  pinned Dapr 1.18.7 runtime with owned loopback Redis, placement and scheduler.
  The state-only topology loaded no pub/sub component. Both sidecars failed to
  finish either outage read within the two-second client budget, then returned
  persisted version 1 and its original ETag. A separate complete replica
  restart read version 2 and its ETag, written through the surviving sidecar
  while the replica was offline. The stale broker delivery and local SignalR
  rejoin and tenant checks still passed. The two exact methods in **Composed
  Direct verification with the owned catalog** passed 2/2 on the private
  Dapr 1.19.1 topology.
- `dotnet build ExternalGatewayConsumer.csproj --configuration Debug -warnaserror -m:1 --verbosity quiet`
  compiled the documented guard call against the revised Gateway DLL with zero
  warnings and errors. The test assembly `IndependentGatewayConsumer` was not
  a friend assembly. The older SDK smoke command in **Direct-only follow-up
  verification** passed separately with zero warnings and errors and resolved
  `Hexalith.EventStore.Gateway/5.8.0`. It is not candidate package evidence.
- `git diff --check` and `jq empty module/hexalith.module-manifest.v2.json docs/brownfield/project-parts.json`
  passed. A `jq -e` comparison with the base manifest, excluding exactly the
  retired runtime binding and integration topic, matched both preserved arrays.

The local candidate Release gate ran in a separate disposable Git checkout:

```bash
dotnet restore Hexalith.EventStore.slnx -p:Configuration=Release \
  -p:UseHexalithProjectReferences=false --verbosity quiet
dotnet build Hexalith.EventStore.slnx --no-restore --configuration Release \
  -warnaserror -m:1 -p:UseHexalithProjectReferences=false --verbosity quiet
python3 scripts/pack-release-packages.py "$TMPDIR/nupkgs" 0.0.0-ci-test
python3 scripts/validate-nuget-packages.py "$TMPDIR/nupkgs"
python3 scripts/validate-consumer-package-references.py "$TMPDIR/nupkgs"
```

Restore and Release build passed with zero warnings and errors. The local feed
contained all 14 declared packages, validated at the synthetic CI test version
`999.0.0-ci-test`. The package gate passed all 13 isolated package consumers
and the one isolated tool consumer. Against that feed,
`dotnet build CandidateGatewayConsumer.csproj --configuration Release -warnaserror -m:1 --verbosity quiet`
compiled the documented guard call without friend access and resolved
`Hexalith.EventStore.Gateway/999.0.0-ci-test`. This verifies the candidate API
from an actual package, separately from the older 5.8.0 smoke build.

No package was published. The story stays `in-review` until hosted checks for
the exact candidate and maintainer PR approval or merge are recorded.

### Final local rerun after the quick recheck

After QR-6–QR-11, a fresh `run-with-temp` checkout with its own Git metadata
reran the Debug builds and exact focused selections above on base
`fdbb5514c82eab439637e5698df64b088672d4d3`. All 733 selected tests passed,
with zero failures, errors, or skips:

- Server.Tests 562, including the two authenticated/unauthenticated MVC
  fallback cases without the pre-CloudEvents guard.
- DomainService.Tests 127 and real-Kestrel ProviderVerification.Tests 13.
- Native actor/catalog 9 on pinned Dapr 1.18.7 and integration readiness/private
  infrastructure 15.
- Dapr 1.18.7 runtime distribution 5, including new writes and changed ETags
  after each outage, persisted readback through the original Dapr client after
  the replica restart, and restored live SignalR credential/tenant denials.
- Dapr 1.19.1 composed Direct and domain-event pub/sub tests 2.

The older Gateway 5.8.0 smoke build and the exact local Release restore, build,
pack, validation and package-consumer commands above passed again. The Release
build had zero warnings and errors. The isolated feed validated 14 packages,
13 package-only consumers and one tool consumer. The commands and counts
above summarize the local run. This evidence is not hosted CI on the PR
candidate, so the approval gate remains open.

### Post-merge CI and local correction

[PR #421](https://github.com/Hexalith/Hexalith.EventStore/pull/421) merged head
`360ee10fee1e65aa14393fe05405ba10f640d654` at
`148b89c79789e6139735edefef39b72a5dd9518e`. The
[PR build-and-test lane](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47505396601/job/145628416904)
and the [main build-and-test lane](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47508750142/job/145639013760)
on `67c5bb9bd1e503534ae31835d255b519c7de4c90` both failed on the same five
`NativeDispatchDiagnosticsTests` cases. The separate
[payload protection lane](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47508749900/job/145638929144)
failed on two migrated Story 8 artifact paths, and the retained
[Phase 4 fixture job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47508749927/job/145638929205)
found no tests after retirement of the custom tooling. Neither is caused by
the Direct-only change. The local corrections below are on
`67c5bb9bd1e503534ae31835d255b519c7de4c90` and have no hosted CI or approval.

In disposable `run-with-temp` checkouts, `aspire start --isolated --non-interactive --nologo --apphost "$apphost" --format Json`,
`aspire wait eventstore --status healthy --timeout 45 --non-interactive --nologo --apphost "$apphost"`,
and the exact-path `aspire stop --apphost "$apphost" --non-interactive --nologo` succeeded before source edits.
The focused unpatched Debug run of `Routing.NativeDispatchDiagnosticsTests`
reproduced 5 failed and 2 passed. The new package-host test reproduced `429`
instead of `404` on the unpatched controller with the production limiter and
startup authorization inventory active.

```bash
dotnet build Hexalith.EventStore.slnx --configuration Release -warnaserror -m:1 \
  -p:UseHexalithProjectReferences=false --verbosity quiet
project=Hexalith.EventStore.Server.Tests
dotnet "tests/$project/bin/Release/net11.0/$project.dll" \
  -class "$project.Routing.NativeDispatchDiagnosticsTests" \
  -class "$project.Controllers.ProjectionSubscriptionMetadataTests"
# Release build: zero warnings and errors. Focused Release tests: 12 passed, 0 failed, 0 skipped.
```

The same package fixture now reaches the normal startup inventory, denies a
missing channel credential, returns the active subscription's normal `429`,
and returns empty `404` with no `Retry-After` or CloudEvents entry for the
retired route. No production authorization policy or active callback quota
changed.

The Debug projects below were built with
`dotnet build "tests/$project/$project.csproj" -c Debug -m:1 -p:UseHexalithProjectReferences=true --verbosity quiet`
and invoked with `dotnet "tests/$project/bin/Debug/net11.0/$project.dll"` and the
following selectors. Each has zero failures or skips.

- **Server.Tests — 586.** The class filters in **Direct-only follow-up verification** plus
  `Authentication.ProductionAuthorityAuthenticationTests`, `Authentication.EventStoreRateLimitPartitionTests`,
  `Authentication.ActorCallbackRateLimitPartitionTests`, `Configuration.EventStoreWorkloadRateLimitTests`,
  `Configuration.CustomHostActorCallbackRateLimitTests`, and `Routing.NativeDispatchDiagnosticsTests`.
- **DomainService.Tests — 127.** `DomainServiceTrustBoundaryTests` and `DomainServiceTrustedEffectAssertionHandlerTests`.
- **ProviderVerification.Tests — 13.** `RealKestrelPactTests`.
- **AppHost.Tests — 18.** `Configuration.AppHostTrustBoundaryModelTests`,
  `Configuration.AppHostAuthenticationModelTests`, and `Configuration.AspireSecurityResourceNamingTests`.
- **QueryRouting.Tests — 17.** Entire assembly.
- **Server.LiveSidecar.Tests — 9.** `Integration.NativeActorCatalogLiveTests` with
  `EVENTSTORE_DAPR_RUNTIME_PROFILE=original`, tools from `python3 -B tools/prepare-route-catalog-tools.py`,
  and separately owned Redis, placement, and scheduler.
- **IntegrationTests — 22.** `Helpers.DaprInvocationReadinessProbeTests` and
  `Security.PrivateAuthenticationInfrastructureTests` (15), followed by
  `ContractTests.SignalRDaprDistributionRuntimeProofTests` (5) with the same owned
  Dapr 1.18.7 infrastructure. That selection proves bounded failure from both sidecars
  and persisted readback after faults and restart. It does not prove two-gateway query parity.
  The Dapr 1.19.1 composed fixture passed the remaining two using `-method`
  `ContractTests.SignalRDaprProjectionDispatchProofTests.IncrementCounter_DirectNotification_EmitsScopedHintWithPersistedReadback`
  and `ContractTests.PubSubDeliveryProofTests.PubSubDelivery_CommandPublished_SubscriberReceivesCloudEvent`,
  each qualified by the test assembly namespace.

The published-package compatibility smoke build also passed with zero warnings
and errors using `dotnet build src/Hexalith.EventStore/Hexalith.EventStore.csproj -c Debug -m:1 --artifacts-path "$TMPDIR/published" -p:HexalithUsePublishedSdkForHostedTests=true -p:UseHexalithProjectReferences=false --verbosity quiet`.

After the Release build above, the disposable candidate package gate passed:

```bash
python3 scripts/pack-release-packages.py "$TMPDIR/nupkgs" 0.0.0-ci-test
python3 scripts/validate-nuget-packages.py "$TMPDIR/nupkgs"
python3 scripts/validate-consumer-package-references.py "$TMPDIR/nupkgs"
git diff --check
```

The synthetic `999.0.0-ci-test` feed validated 14 packages, 13 isolated package
consumers, and one isolated tool consumer. No package was published. Story 5.5
remains `in-review` pending required green CI and maintainer PR approval or merge
for the exact correction candidate.

### Resumed quick-review verification

The local candidate was verified against base
`67c5bb9bd1e503534ae31835d255b519c7de4c90`. Before the additional
corrections, the isolated AppHost started, reported `eventstore` healthy,
and stopped by exact AppHost path. No shared AppHost was changed.

The disposable Debug source-reference builds used
`dotnet build "tests/$project/$project.csproj" -c Debug -m:1 -p:UseHexalithProjectReferences=true --verbosity quiet`.
The xUnit assembly invocations used the same class selectors as
**Post-merge CI and local correction**. Server.Tests passed 588/588, including
the tracked-content secret scan and both new channel credential-conflict cases.
DomainService.Tests passed 127/127 and ProviderVerification.Tests passed 13/13.
IntegrationTests passed 15/15 readiness/private-infrastructure cases, 5/5
runtime distribution cases on pinned Dapr 1.18.7, and both composed Direct
notification and domain-event pub/sub methods on the private Dapr 1.19.1
topology. The two outage modes now prove that both sidecars read the new
version and agree on its changed ETag after recovery.
The pinned native actor/catalog selection passed 9/9 on one full rerun.
The first attempt was 8/9 because Dapr 1.18.7 could not connect to the
test's private Redis port in the declarative in-memory case. The retry
used the same selection and runtime without changing or skipping any test.
The selected Debug lanes finished with 759 passing results and no skips.

The disposable Release solution build used the same command recorded above
and finished with zero warnings and errors. The exact final test source passed
12/12 focused Server cases, 18/18 AppHost cases, and 17/17 QueryRouting cases
using the recorded selectors. The earlier run of the same product source
also passed the Release package gate for 14 packages, 13 isolated package
consumers, and one tool consumer. The only intervening changes generated
test credential markers at runtime. No package was published.

[PR #422](https://github.com/Hexalith/Hexalith.EventStore/pull/422) was open
at `be63768a243dc3859e4f3ca3bd3b0a59a811be13`. Its
[build-and-test check](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47510307172/job/145643801281)
passed, but the PR changes only the native diagnostic test file. It does not
contain or verify this gateway correction. Keep the story in review until
the exact candidate has green required checks and maintainer PR approval or
merge.

### Gateway correction closure verification

The gateway correction is already on `main` at
[`cedd56d543c24930805385d320f04f148c41ee46`](https://github.com/Hexalith/Hexalith.EventStore/commit/cedd56d543c24930805385d320f04f148c41ee46).
GitHub lists no Actions runs or associated pull requests for that exact SHA.
[PR #422](https://github.com/Hexalith/Hexalith.EventStore/pull/422) subsequently
closed without merging. [CI run 47519016269](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47519016269)
passed on descendant `e8ca5208013304df72fa1ec56b46830cc3138bc4`, which is
coverage of the integrated correction but not exact-commit or PR evidence.

The closure candidate adds an independently compiled Gateway package consumer
and expands the real-sidecar persisted freshness and gateway quota tests. The
[blocking test report on current main](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47626561516/job/146009249738)
also identified a fixed fixture signing key in `ForwardedOwnerQueryCallerTests`.
Generate that key at test runtime without changing the authentication tests'
expectations or the scanner. No production authorization or rate-limit logic
changes in this follow-up.

The local candidate was tested in disposable checkouts of
`6f47954c918c4987ef14696fab6a4a78871e7686`. The isolated AppHost reported
`eventstore` healthy and was stopped by its exact path before source edits.
Release built with zero warnings and errors. The gateway, ETag, diagnostic,
forwarded-owner, and tracked-secret tests passed 367/367, with no skips.
The synthetic feed contained all 14 packages. The independent package-only
Gateway consumer compiled with zero warnings and errors.

```bash
dotnet build Hexalith.EventStore.slnx --configuration Release -warnaserror -m:1 \
  -p:UseHexalithProjectReferences=false --verbosity quiet
project=Hexalith.EventStore.Server.Tests
dotnet "tests/$project/bin/Release/net11.0/$project.dll" \
  -class "$project.Controllers.ProjectionSubscriptionMetadataTests" \
  -class "$project.Security.SecretsProtectionTests" \
  -class "$project.Authentication.ForwardedOwnerQueryCallerTests" \
  -class "$project.Integration.ETagActorIntegrationTests" \
  -class "$project.Routing.NativeDispatchDiagnosticsTests"
python3 -B scripts/pack-release-packages.py "$TMPDIR/nupkgs" 0.0.0-ci-test --no-build
python3 -B scripts/validate-consumer-package-references.py "$TMPDIR/nupkgs" \
  --package Hexalith.EventStore.Gateway
git diff --check
```

The pinned Dapr 1.18.7 native-catalog suite passed 9/9 with no skips. Both
credential-conflict cases returned `401`, then actor deactivation and readback
showed unchanged persisted ETags. The package tooling suite passed 5/5.

```bash
project=Hexalith.EventStore.Server.LiveSidecar.Tests
dotnet build "tests/$project/$project.csproj" -c Debug -m:1 \
  -p:UseHexalithProjectReferences=true --verbosity quiet
python3 -B tools/prepare-route-catalog-tools.py
# With the emitted tool paths and owned placement and scheduler ports:
EVENTSTORE_DAPR_RUNTIME_PROFILE=original \
  dotnet "tests/$project/bin/Debug/net11.0/$project.dll" \
    -class "$project.Integration.NativeActorCatalogLiveTests"
run-with-temp python3 -B -m unittest discover -s tools/tests -p test_package_consumer_environment.py
```

[PR #425](https://github.com/Hexalith/Hexalith.EventStore/pull/425) is the
replacement review for exact head `69b05b967b52fc39e8ee0c3bd71a85ad2f38e53b`.
GitHub registered [CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292569)
and [live-sidecar integration](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292353)
on that SHA. The full Server suite on that exact commit built in Release.
With the root-declared Tenants source present and an empty disposable
NuGet cache, it passed 8,976 tests, with zero failures and 25 existing skips.
The first local run lacked the Tenants source and restored a cached
Tenants.Contracts 7.0.0 archive whose SHA-256 did not match the published
artifact. Neither fixture constraint was relaxed for the clean run.

```bash
project=Hexalith.EventStore.Server.Tests
dotnet build "tests/$project/$project.csproj" -c Release -warnaserror -m:1 \
  -p:UseHexalithProjectReferences=false --verbosity quiet
dotnet "tests/$project/bin/Release/net11.0/$project.dll"
```

The [required hosted build-and-test job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292569/job/146040129562)
passed on the PR head. Its Server TRX confirms 8,976 passed, zero failed,
and 25 not executed. The tracked reusable-content scan passed.

Six of seven required checks passed on that head. The
[required live-sidecar job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292353/job/146040128513)
reported 367 passed, one failed, and four not executed. The sole failure,
`ProjectionExpiryAndScratchRecoveryLiveTests.UnqualifiedRedisTransactionRefusesSuccessForBothDeadlineAndLegacyPartialExecution`,
was reproduced at the same line and with the same `ArgumentNullException`
on unchanged base `6f47954c918c4987ef14696fab6a4a78871e7686` using Dapr
1.19.3. The test assumes a rejected Redis transaction persists a partial
write. [Dapr 1.19.2](https://github.com/dapr/dapr/releases/tag/v1.19.2#state-stores-did-not-enforce-etags-and-first-write-consistently)
made standalone Redis reject that transaction atomically, and the base
workflow moved from 1.18.2 to 1.19.3 before this PR. No Story 5.5 case failed.
An unchanged hosted retry would exercise the same provider mismatch.

```bash
project=Hexalith.EventStore.Server.LiveSidecar.Tests
dotnet build "tests/$project/$project.csproj" -c Release -warnaserror -m:1 \
  -p:UseHexalithProjectReferences=false --verbosity quiet
EVENTSTORE_TEST_DAPRD_PATH=/home/administrator/.dapr/bin/daprd \
  EVENTSTORE_TEST_REDIS_PORT=6379 EVENTSTORE_TEST_PLACEMENT_PORT=50005 \
  EVENTSTORE_TEST_SCHEDULER_PORT=50006 \
  dotnet "tests/$project/bin/Release/net11.0/$project.dll" \
    -method "$project.Integration.ProjectionExpiryAndScratchRecoveryLiveTests.UnqualifiedRedisTransactionRefusesSuccessForBothDeadlineAndLegacyPartialExecution"
```

The [non-required legacy Phase 4 fixture job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292378/job/146040128287)
still finds zero tests, as on the preceding `main` run. The separate
[non-required payload lifecycle job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292250/job/146040128972)
installs Dapr 1.19.3 from the base branch configuration, while its PF-02
fixture requires 1.18.7. The [base branch job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47635374161)
failed with the same mismatch. Required green checks and explicit
maintainer approval or merge are still required for `done`.

### Hosted CI and Integration Tests closure verification — 2026-12-06

Both closure pull requests are merged into `main`:
- [PR #425](https://github.com/Hexalith/Hexalith.EventStore/pull/425) (`test(gateway): verify retired callback trust boundary`) merged head `69b05b967b52fc39e8ee0c3bd71a85ad2f38e53b` at [`1f600ed8978cd78d5e18d7795c30278dacd048df`](https://github.com/Hexalith/Hexalith.EventStore/commit/1f600ed8978cd78d5e18d7795c30278dacd048df) on `2026-12-06T11:41:57Z`.
- [PR #428](https://github.com/Hexalith/Hexalith.EventStore/pull/428) (`test(projections): qualify redis transaction rejection`) merged head `d359fd39f86bd79f9f82de27986cd5a908092e3f` at [`22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969`](https://github.com/Hexalith/Hexalith.EventStore/commit/22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969) on `2026-12-06T12:03:22Z`, resolving the Dapr 1.19.3 standalone Redis transaction qualification mismatch without changing Story 5.5 production behavior or checks.

Verified hosted runs and required branch-protection checks (`gh api repos/Hexalith/Hexalith.EventStore/rules/branches/main`, `gh run list`, `gh run view`, `gh api .../commits/22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969/check-runs --paginate`, and downloaded TRX artifacts):

```bash
gh api repos/Hexalith/Hexalith.EventStore/rules/branches/main
gh run list -R Hexalith/Hexalith.EventStore --commit 22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969 --json databaseId,workflowName,status,conclusion,url,event,headSha
gh run view 47647103127 -R Hexalith/Hexalith.EventStore --json databaseId,workflowName,status,conclusion,url,headSha,jobs
gh run view 47647102877 -R Hexalith/Hexalith.EventStore --json databaseId,workflowName,status,conclusion,url,headSha,jobs
gh pr checks 425 -R Hexalith/Hexalith.EventStore
gh pr checks 428 -R Hexalith/Hexalith.EventStore
```

All seven required `main` checks are green:
- `ci / build-and-test` — **success** in [CI run 47647103127 / job 146074442175](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647103127/job/146074442175) on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969`. The `blocking-test-results` artifact records **18,491 passed, 0 failed, 57 not executed** across 20 test projects (including `Server.Tests`: 8,976 passed / 0 failed / 25 not executed; `DomainService.Tests`: 1,634 passed / 0 failed / 9 not executed; `AppHost.Tests`: 418 passed / 0 failed / 0 not executed; `ProviderVerification.Tests`: 83 passed / 0 failed / 0 not executed; `ServiceDefaults.Tests`: 160 passed / 0 failed / 0 not executed; `SignalR.Tests`: 69 passed / 0 failed / 0 not executed; `QueryRouting.Tests`: 17 passed / 0 failed / 0 not executed; `Admin.Server.Tests`: 868 passed / 0 failed / 13 not executed; `Admin.Server.Host.Tests`: 70 passed / 0 failed / 0 not executed; `Testing.Integration.Tests`: 72 passed / 0 failed / 0 not executed). Package consumer reference validation and the tracked-content secret scan passed.
- `ci / tenants-source-mode` — **success** in [CI run 47647103127 / job 146074442121](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647103127/job/146074442121) on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969` (`tenants-source-mode-test-results`: **7 passed, 0 failed, 0 not executed**).
- `live-sidecar` — **success** in [Integration Tests run 47647102877 / job 146074439530](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647102877/job/146074439530) on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969` (`live-sidecar-test-results`: `live-sidecar-results.trx` **369 passed, 0 failed, 4 not executed**; `integration-parallelization-results.trx` **1 passed, 0 failed, 0 not executed**). Also **success** on [PR #428 / job 146074378408](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647085160/job/146074378408).
- `advisory` — **success** in [Advisory Tests run 47647102816 / job 146074438643](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647102816/job/146074438643) on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969`.
- `codeql / analyze` — **success** in [CodeQL run 47647103160 / job 146074441344](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647103160/job/146074441344) on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969`.
- `commitlint / commitlint` — **success** in [Commitlint run 47647103283 / job 146074440758](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647103283/job/146074440758) on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969`.
- `dependency-review / dependency-review` (pull-request-only check) — **success** on both [PR #425 / job 146040129224](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292619/job/146040129224) and [PR #428 / job 146074379749](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647085500/job/146074379749).

Additional non-required jobs on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969` also succeeded, including `ci / contracts`, `ci / folded-snapshot-compatibility`, `ci / checkpointed process packages`, `ci / semantic-release-governance`, `published-compatibility` ([run 47647102877 / job 146074439192](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647102877/job/146074439192)), `payload-protection`, and `payload-protection-lifecycle`. The sole failing non-required workflow on `22a3557acda9fb4d1a1a7dbf7a68660a9b2f1969` is the retired legacy [Phase 4 gate risk matrix](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47647102838) (`Ran 0 tests`, exit 5), which is outside required branch protection.

## Migrated epic acceptance criteria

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

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R5 — FR28 in the approved v6 planning sources.
- R8 — NFR1 in the approved v6 planning sources.
- R9 — NFR2 in the approved v6 planning sources.
