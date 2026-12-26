---
title: "Reserved System Tenant Provisioning Guard"
ticket: 10
status: done
interactive: false
review: medium
review_source: default
lenses_ran: [boundary, admin, effects]
review_model: "session model"
baseline_revision: "17e7a970f1768c7d8d3765ad693722419127ff46"
---

## Verification & AC Proof

[Story 5.10](../../../archive-v6/epics.md#story-510-reserved-system-tenant-provisioning-guard) implements the reserved-name part of R9 and NFR2. Source locations below start under `src/Hexalith.EventStore` with the indicated project suffix. Test class names refer to the direct xUnit runs below.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| R9 | `.Contracts/Identity/TenantCanonicalizer.cs:15`, `.Contracts/Identity/TenantProvisioningGuard.cs:9` | `TenantProvisioningGuardTests.ReservedCasePermutationsHaveNoCanonicalOutput` | All 64 ASCII case permutations return `tenant-id-reserved` with no usable ID. |
| NFR2 | `.ServiceDefaults/Routing/TenantProvisioningProblem.cs:12`, `.Admin.Server/Authorization/AdminTenantAuthorizationFilter.cs:62` | `AdminAuthorizationIntegrationTests.ProvisioningRefusalPrecedesSubmission` | HTTP 400, field `tenantId`, message “This tenant ID cannot be used.” No lookup or resource identifier in the refusal. Ambiguous or malformed Admin scope retains HTTP 403. |
| AC1 · one stable support-safe validation code | `.Admin.Abstractions/Models/Tenants/CreateTenantRequest.cs:20`, `.Admin.Server/Controllers/AdminTenantsController.cs:115`, `.Admin.Server/Services/DaprTenantCommandService.cs:102` | `AdminTenantsControllerTests`, `DaprTenantCommandServiceTests.ProvisioningRefusesInvalidTarget`, `AdminAuthorizationIntegrationTests` | No Dapr request construction or HTTP call. Direct controller and service refusals use the same code and no operation ID is allocated. |
| AC2 · every available entry point | `.Client/Gateway/EventStoreGatewayClient.cs:430`, `.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs:21`, `.ServiceDefaults/Routing/RouteCatalogServiceCollectionExtensions.cs:89`, `/Controllers/CommandsController.cs:157`, `/Controllers/ReplayController.cs:239` | `EventStoreGatewayClientTests.ProvisioningFailsLocally`, `GeneratedCatalogScopePreflightTests`, `PlatformScopeGrantPreflightTests`, `ReplayControllerTests.PlatformCreationReplayOnlyAcquiresDispatchLeaseForValidTargets` | Human, workload and bound clients refuse locally for both `CreateTenant` and `CreateSyntheticTenant`. Server tests reject direct, generated (`Order = -2001` before `ModelStateInvalidFilter`) and archived creation before dispatch. Platform replay returns 403 without the create permission and 400 for an authorized reserved target. |
| AC3 · persisted before/after evidence | `.Admin.Server/Authorization/AdminTenantAuthorizationFilter.cs:71`, `/Controllers/CommandsController.cs:157` | `TenantProvisioningLiveSidecarTests.ReservedTargetsDoNotChangeDurableState` | Positive Admin create stored a Dapr receipt for `platform:tenants` and `system-1`. Nine authenticated refusals across Admin and the live-wired direct gateway (`create-tenant` and `create-synthetic-tenant`) left the app-scoped Redis key set, DUMP bytes, per-type actor counts, and wired fixture invoker/status/publisher/dead-letter counters unchanged; a subsequent direct gateway positive control (`system-1`) executed `AggregateActor` `system:tenants:system-1` to `Completed` and persisted Redis state. |
| AC4 · normalization-equivalent input | `.Contracts/Identity/TenantProvisioningGuard.cs:61`, `.Admin.Server/Authorization/AdminTenantAuthorizationFilter.cs:134`, `/Extensions/ServiceCollectionExtensions.cs:532`, `.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs:37` | `TenantProvisioningGuardTests`, `AdminAuthorizationIntegrationTests`, `GeneratedCatalogScopePreflightTests`, `PlatformCommandModelValidationTests` | Escapes, case variants, UTF-8/UTF-16LE across both Admin and generated REST filters, malformed surrogates, whitespace, confusables, repeated JSON fields and inconsistent addresses covered. Both neighbors proceed. |
| AC5 · legitimate platform bootstrap and internal routing | `.Admin.Server/Services/DaprTenantCommandService.cs:219`, `.Contracts/Identity/TenantProvisioningGuard.cs:29` | `PlatformCommandModelValidationTests`, `TenantProvisioningGuardTests.OtherOperationsRetainTheirStorageContracts`, `TenantBootstrapHealthTests` | A real signed human request from the Admin service enters the gateway as `platform:tenants`. The terminal sees `system` and `system-1` once. The raw storage scope and public bootstrap remain forbidden. Two fresh runs of the isolated owner bootstrap returned HTTP 202, Completed with one event at sequence 1, and the configured administrator in the projected membership. |
| AC6 · accessible inline error | `.Admin.UI/Pages/Tenants.razor:246,808`, `.Admin.UI/Services/AdminTenantApiClient.cs:112` | `TenantsPageTests`, `AdminTenantApiClientTests`, `TenantProvisioningBrowserTests` | bUnit verifies zero API calls, no toast and canonical confirmation. Chromium verifies the inline error, ARIA association, disabled action, keyboard focus recovery and correction. The page reported no console or page errors. |
| AC7 · all affected Admin, EventStore, Tenants consumer/source-mode | See main CI and replay recheck and final cross-repository checks | Release solution builds, AppHost, individual assemblies, source-mode integration and browser checks | Hosted CI on the final patch is **NOT VERIFIED**. The latest main run failed in AppHost. Both failures reproduced and passed locally after the correction. |

### Boundary inventory

- Admin compatibility POST `/api/v1/admin/tenants` and the Create Tenant dialog share the Contracts guard. The invocation-only profile gains no route. `rg CreateTenant src/Hexalith.EventStore.Admin.Cli src/Hexalith.EventStore.Admin.Mcp` found no Admin create verb or tool.
- The Tenants owner declares POST `/api/tenants/{tenantId}` and `CreateTenant` (`references/Hexalith.Tenants/src/Hexalith.Tenants.Contracts/Commands/CreateTenant.cs:10`) plus internal `CreateSyntheticTenant` (`create-synthetic-tenant`). The generated REST filter runs at `Order = -2001` (before `ModelStateInvalidFilter`), checks scope first, then checks route reserved identity and raw UTF-8/UTF-16LE body fields before catalog acquisition. The SDK, gateway, and replay handle both `CreateTenant` and `CreateSyntheticTenant` discriminators, short CLR names, and qualified aliases. No caller-supplied exception exists.
- **Ruling** — Apply AD-27 to public scope and Admin input. Admin displays and submits the same lowercase ID. Compare the reserved name via the canonicalizer everywhere. Preserve exact owner aggregate addresses, including dots, underscores and case, for already-addressed commands. Reject inconsistent addresses. The owner defines these as case-sensitive IDs of up to 256 characters. Rewriting them would redirect an existing signed command.
- **Tenants owner handoff** — In Tenants v8.2.6, `CreateTenantFlow.razor:893` constructs a local intent. `TenantsRestQueryClient.cs:69` rejects a reserved baseline lookup locally. The SDK blocks submission. `TenantCommandGateway.cs:733` maps HTTP 400 to a generic form error. The field-specific accessibility evidence covers the EventStore Admin dialog. No reference repository changed.

## Review

### 2026-12-25 main verification

Three independent reviewers used the session model for the medium review. They checked the shared boundary, Admin and UI, and durable effects including replay. Follow-up review found no remaining defect in the production replay path. The earlier reviews below cover prior revisions.

- Five of 39 replay cases failed before the fix. Three rejected platform requests advanced `LastLease` from 0 to 1. Two empty creation archives returned HTTP 400 instead of the documented HTTP 500. `ReplayController.cs:239` now reads the catalog for a refusal, checks permissions, and validates stored fields without constructing a command. An authorized valid neighbor still acquires one dispatch lease.
- The hosted fixture also exposed a write to `system:historical-creation:command-index` when replay resolved a correlation ID with an expired mapping. `DaprCommandCorrelationIndex.cs:115` retains expiry filtering and skips advisory writes during replay. Ordinary lookups still maintain the index.
- Retained the full Redis comparison. Background index refresh was a possible source of test noise, but the reproduced difference was the command index itself. The test still checks every key and value in all three databases.
- Independent review confirmed the exact Platform 7.5.1 comparison described below. The separate Tenants UI field-message limitation remains with its owner.
- The final review checked all three JSON submission actions, their authentication and binding filters, and the Tenants caller. No functional finding remained after the form provider fix.

### Earlier implementation review

High. Four fresh session-model reviewers examined control flow, cross-file behavior, test gaps and the architecture contract, followed by one independent post-fix sweep. The session model served as fallback. The first three ran concurrently, followed by the fourth within the available agent slots. Coverage included untracked files, generated REST, Admin authorization and UX, catalog mapping, the SDK, replay, owner contracts and durable observation.

- Initial red runs failed 9/67 Admin server cases, 8/85 UI cases and 7/52 server cases. The initial focused runs then passed 67/67, 85/85 and 52/52.
- Review reproduced 5/19 guard failures and 5/101 server failures. Fixed owner grammar and exact comparison, malformed UTF-16 escapes, duplicate command fields, replay, Admin creation scope and the canonical confirmation target. The gateway had accepted shadowed targets with HTTP 202 and a reserved archive replay had returned Accepted.
- The final sweep found UTF-16LE input was rejected before MVC. A probe confirmed both `system` and `system-1` failed at that step. Transcoding now preserves the original body. The expanded source-mode server run passed 106/106. The live test uses the real gateway mediator after review.
- No findings were dismissed. The suite measures durable contents and command boundaries. The test substitutes a durable receiver for the Admin transport and exercises the production gateway separately. It does not instrument every external broker, SignalR client or deployment service independently.

### Execution record

Ran in private `run-with-temp` workspaces with .NET 11.0.1. The source copy contains the root-declared references. Release uses the package configuration. The user authorized uncommitted changes on `main`. Concurrent Admin interop changes through `0a666a37c` were present at final verification. The later workload retry edits, including a separate hunk after the guard in `CommandsController.cs`, are outside this result. The 30 file hashes match both the Debug and Release snapshots. Only `CommandsController.cs` differs from the shared checkout due to concurrent work. The isolated patch applies in reverse with `git apply --reverse --check` in the shared checkout. No index or history mutation was made.

- `dotnet build Hexalith.EventStore.slnx -c Release -m:6 -p:UseSharedCompilation=false` exited 0 with 0 warnings and 0 errors. `git diff --check` passed on the story paths.
- Source builds used `dotnet build tests/<project> -c Debug -m:4 -p:UseHexalithProjectReferences=true -p:UseSharedCompilation=false`. Ran test projects separately with `dotnet tests/<project>/bin/<configuration>/net11.0/<project>.dll`. Source consumer projects have the prefix `references/Hexalith.Tenants/`. Counts include suite-declared skips.
- Debug focused tests used `-class` with `TenantProvisioningGuardTests` (19/19), `PlatformCommandModelValidationTests`, `PlatformScopeGrantPreflightTests`, `GeneratedCatalogScopePreflightTests` and `ReplayControllerTests` (106/106 together), `TenantProvisioningLiveSidecarTests` (1/1). Integration classes `GatewayPreAdmissionAuthorizationIntegrationTests`, `MultiTenantStorageIsolationTests` and `CommandStatusIsolationTests` passed 16/16.
- Generated REST component check used Kestrel, the built Tenants API controller assembly, real bearer authentication and the SDK filter. Both UTF-8 and UTF-16LE returned HTTP 400 with `tenant-id-reserved` for `system` and `SyStEm`, HTTP 400 with `invalid-request` for a duplicate ID and HTTP 503 at catalog acquisition for `systemic`. All 8 expected outcomes matched. This probe proves preflight only. The standalone host with no registered catalog returned HTTP 503 and the incomplete Development profile stopped for missing authority configuration.
- Local logs, snapshot hashes and the story-only patch are under `artifacts/story-5-10-172709/`. The patch excludes the ticket record and concurrent work. The checks recorded below use the reviewed snapshots. Early scratch runs lacked Git metadata, a Builds tool path and a Tenants source path. Reruns used local copies of existing metadata and root-declared sources. No submodule was initialized or updated.

### Test results

The table gives xUnit counts for the indicated run. Rows overlap for targeted reruns. The `test-summary.tsv`, `failed-tests.tsv` and `exit-codes.log` files in the local evidence directory include earlier attempts. The logs omit test arguments and service credentials.

| Project or selection | Mode | Passed | Failed | Skipped | Not run | Exit |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| Admin.Abstractions.Tests | Release | 531 | 0 | 0 | 0 | 0 |
| Admin.Cli.Tests | Release | 387 | 0 | 0 | 0 | 0 |
| Admin.Mcp.Tests | Release | 427 | 0 | 8 | 0 | 0 |
| Admin.Server.Host.Tests | Release | 169 | 0 | 0 | 0 | 0 |
| Admin.Server.Tests | Release | 933 | 0 | 13 | 0 | 0 |
| Admin.UI.Tests | Release | 1310 | 0 | 0 | 0 | 0 |
| Admin.UI.E2E | Release | 52 | 0 | 2 | 0 | 0 |
| Admin.UI.E2E provisioning only | Debug and Release | 1 each | 0 | 0 | 0 | 0 |
| Client.Tests | Release | 2733 | 0 | 2 | 0 | 0 |
| RestApi.Generators.Tests | Release | 355 | 0 | 0 | 0 | 0 |
| ServiceDefaults.Tests | Release | 210 | 0 | 0 | 0 | 0 |
| Server.Tests | Release | 10202 | 0 | 25 | 1 | 0 |
| Server.Tests focused after review | Release | 117 | 0 | 0 | 0 | 0 |
| Server.LiveSidecar.Tests provisioning only | Release | 1 | 0 | 0 | 0 | 0 |
| Contracts.Tests | Release | 1921 | 4 | 2 | 0 | 1 |
| ContractsPackageDependencyTests rerun | Release | 43 | 0 | 0 | 0 | 0 |
| ContractsConsumerAuthoritySurfaceTests rerun | Release | 1 | 0 | 0 | 0 | 0 |
| IntegrationTests admission and isolation | Debug | 16 | 0 | 0 | 0 | 0 |
| IntegrationTests EventStore and Serialization | Debug | 133 | 12 | 0 | 0 | 1 |
| IntegrationTests bootstrap | Debug | 0 | 1 | 0 | 0 | 1 |
| Tenants.Contracts.Tests | Debug | 875 | 2 | 0 | 0 | 1 |
| Tenants.Client.Tests | Debug | 124 | 0 | 0 | 0 | 0 |
| Tenants.Server.Tests | Debug | 2020 | 0 | 0 | 0 | 0 |

- The first Admin UI run failed two neighbor cases because the test expected a fixed tenant name in the toast. Corrected the assertions and reran all 1310 tests. The browser test waits for hydration. After fixture startup timeouts, the final Debug and Release browser runs both passed.
- The first Server run failed 96 cases with missing revision and fixture data and changes to loaded assemblies during the Release build. The fresh run with stable outputs supersedes it. The one opt-in benchmark, `FreshExecutableStreamDigestTests.MeasureCompleteWarmExecutableStreamObservation`, passed separately with `-explicit only` (exit 0).
- Four Contracts cases exceeded the 60-second MSBuild evaluation timeout. The combined retry passed 41/44. `ContractsPackageDependencyTests.AuthorizedRootPackageAdapterPreservesAllOtherAuthorityChecksAsync` failed for `none`, `effective` and `crlf-authority` in the broad run. All 43 class cases passed with `DOTNET_PROCESSOR_COUNT=2`. `ContractsConsumerAuthoritySurfaceTests.SharedConsumerAuthorityValidatorPassesForEveryTrackedMsBuildSurfaceAsync` passed with `DOTNET_PROCESSOR_COUNT=6` across all 74 tracked projects. Both reruns used `-class` and the original timeouts.

### Initial failures investigated below

- `dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net11.0/Hexalith.EventStore.IntegrationTests.dll -class Hexalith.EventStore.IntegrationTests.ContractTests.TenantBootstrapHealthTests` exited 1 (1 failed). The general Aspire host reported HTTP 503 with `route-catalog` unhealthy and `configuration-missing`. The projection writer cutover timed out before the test body. `src/Hexalith.EventStore.Aspire/RouteCatalogTopologyGuard.cs:27` explicitly refuses unqualified activation. No readiness or catalog rule was changed.
- The same assembly with `-namespace Hexalith.EventStore.IntegrationTests.EventStore -namespace Hexalith.EventStore.IntegrationTests.Serialization` exited 1 (133 passed, 12 failed). All 12 failures came from `JwtAuthenticationIntegrationTests` fixture startup. Under a new private temp root the fixture requested `DaprComponents/openbao.yaml`, while the AppHost declares `secretstore-openbao.yaml`. The supported `EnableOpenBao=false` development run still timed out on projection writer cutover with degraded health. Neither run reached those 12 assertions.
- `dotnet build tests/Hexalith.Tenants.IntegrationTests -c Debug -m:3 -p:UseHexalithProjectReferences=true -p:UseSharedCompilation=false` from the copied Tenants root exited 1. FrontComposer does not qualify the selected EventStore 7.5.1 catalog. With `-p:HexalithFrontComposerFromSource=false` the build used the pinned FrontComposer package and failed NU1903 on YamlDotNet 18.1.0 in Commons.Aspire. No dependency or audit setting changed. The dedicated Tenants owner topology is NOT VERIFIED.
- `dotnet references/Hexalith.Tenants/tests/Hexalith.Tenants.Contracts.Tests/bin/Debug/net11.0/Hexalith.Tenants.Contracts.Tests.dll` exited 1. After supplying the existing Builds path in the disposable workspace, 2 of 877 tests still failed. `ReleaseArtifactVerificationTests.NormalPublicationPassesOfflineArtifactControls` saw an expired deadline and a 10-second package wait in its Python suite. `PartialReleaseRecoveryWorkflowTests.RecoveryPipelinePassesOfflineDestinationControls` exceeded 15 minutes. Both concern offline publication checks in the reference repository.

### Failure follow-up on 2026-12-24

The shared checkout advanced to `fb95591926233087e5f0daf4dcaf256095f65a64` during this work. Follow-up edits are confined to EventStore integration fixtures, their project and this result. The Debug and Release copies of the integration sources match the working tree. The reference consumer build used the earlier `219a37ffa` copy with the guard applied. No dependency versions, audit rules, submodules, production policies or test exclusions changed. The new logs are in `artifacts/story-5-10-fix-1958/`. Service logs and temporary credentials stay in disposable workspaces.

- Red regression against the previous Redis lease reproduced a successful HTTP cutover with an invisible marker and failure to observe a foreign lock. The lease now activates and restores in operational DB 1. The test checks that a DB 0 actor sentinel survives. The private transport also retains the staged OpenBao component by type, including its endpoint, scope and token path.
- The Development bootstrap test uses an isolated gateway, Tenants and Tenants API with the owner catalog, bound workload credentials and invocation policy. The fixture administrator activates the writer protocol. A different principal reads command status and membership with the platform read grant and no global administrator claim. The private receipt ties the command IDs to the serving attempt, root digest and configured principal. The assertion still requires terminal status and projected membership over HTTP.
- Source integration builds used `dotnet build tests/Hexalith.EventStore.IntegrationTests -c Debug -m:5 -p:UseHexalithProjectReferences=true -p:UseSharedCompilation=false` and incremental rebuilds of the changed test assembly. Live runs used `TMPDIR=/var/tmp run-with-temp` outside repository ancestry for private catalog custody. The xUnit commands below use the assembly invocation in the execution record with the listed classes or namespaces.
- From the Tenants copy, `dotnet build tests/Hexalith.Tenants.IntegrationTests -c Debug -m:3 -p:HexalithBuildsRoot="$TMPDIR/es/references/Hexalith.Builds" -p:UseHexalithProjectReferences=true -p:UseSharedCompilation=false -p:HexalithFrontComposerFromSource=false -p:HexalithCommonsFromSource=false -p:HexalithMemoriesFromSource=false` exited 0 with three CS0618 warnings in the Tenants AppHost and no errors. This exercises the EventStore source with pinned supporting packages. The all-source dependency graph and the separate job-qualified four-host `SourceCatalogOwnerProfileTests` remain NOT VERIFIED.
- `dotnet build Hexalith.EventStore.slnx -c Release -m:4 -p:UseSharedCompilation=false` exited 0 with zero warnings and zero errors, including the final integration sources.

| Selection | Configuration | Passed | Failed | Skipped | Not run | Exit |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| ProjectionDeliveryWriterProtocolTestLeaseTests, ProjectionDeliveryWriterProtocolCutoverPolicyTests, PrivateAuthenticationInfrastructureTests | Debug | 21 | 0 | 0 | 0 | 0 |
| EventStore and Serialization namespaces including JwtAuthenticationIntegrationTests | Debug | 145 | 0 | 0 | 0 | 0 |
| TenantsApiGeneratedControllerTests, TenantOwnerSourceGatewayTests, TenantsApiGatewayHandlerTests, CommandApiRuntimeIntegrationTests, AspireTopologyBootstrapTests | Debug | 407 | 0 | 0 | 0 | 0 |
| TenantProvisioningLiveSidecarTests | Release | 1 | 0 | 0 | 0 | 0 |
| Tenants ReleaseArtifactVerificationTests and PartialReleaseRecoveryWorkflowTests | Debug | 1 | 1 | 0 | 0 | 1 |
| TenantBootstrapHealthTests, two independent runs | Debug | 1 each | 0 | 0 | 0 | 0 |
| Tenants PartialReleaseRecoveryWorkflowTests alone, Python 3.11.15 | Debug | 0 | 1 | 0 | 0 | 1 |
| Tenants PartialReleaseRecoveryWorkflowTests final retry, private memory-backed scratch | Debug | 1 | 0 | 0 | 0 | 0 |
| ContractsConsumerAuthoritySurfaceTests, 74 tracked projects | Release | 1 | 0 | 0 | 0 | 0 |

The follow-up review checked the two Redis databases, foreign-lock preservation and failure restoration, catalog custody, issuer and read principal separation, bootstrap identity, and owner projection routing. The first live read returned HTTP 500 after Dapr actor lookup retries. Restoring the default `AggregateActor` name in the private placement service resolved this. The test reads the configured owner receipt instead of relying on log retention and still verifies completion and membership within the original 60-second observation window. The two passing runs took 94.013 and 73.469 seconds including infrastructure setup and disposal.

The Tenants publication check passed on retry. With the root Builds sources available in the temporary copy, `dotnet tests/Hexalith.Tenants.Contracts.Tests/bin/Debug/net11.0/Hexalith.Tenants.Contracts.Tests.dll -class Hexalith.Tenants.Contracts.Tests.PartialReleaseRecoveryWorkflowTests` from the Tenants root exited 1 after 902.557 seconds. The unchanged 15-minute deadline in `OfflineReleaseControls.cs:34` cancelled the wait for the offline Python process. No deployment or publication was attempted.

For a separate diagnostic run, collected all 46 methods in `tests/scripts/test_partial_release_recovery.py` and ran each with `run-with-temp python3 tests/scripts/test_partial_release_recovery.py PartialReleaseRecoveryTests.<method>` using six concurrent workers and Python 3.11.15. All 46 returned exit 0 and `OK`. Their individual durations summed to 1086.621 seconds. `recovery-cases.summary` and `recovery-timing.tsv` record each result and duration. This run checks each case independently of the wrapper deadline. `sources.sha256` matched all eight follow-up code and test files in both build snapshots.

**Final verification** — The same unmodified recovery wrapper passed in 733.026 seconds with the original 900-second deadline. From the temporary Tenants root, ran `TMPDIR=/dev/shm run-with-temp dotnet tests/Hexalith.Tenants.Contracts.Tests/bin/Debug/net11.0/Hexalith.Tenants.Contracts.Tests.dll -class Hexalith.Tenants.Contracts.Tests.PartialReleaseRecoveryWorkflowTests` with Python 3.11.15 first on PATH. The host load had also fallen. The two passing class reruns cover both failures from the original 877-test run. See `offline.tests` and `offram.summary`.

The Release copy initially lacked the Builds origin metadata. After copying the original URL at the same Builds revision in scratch, `DOTNET_PROCESSOR_COUNT=6 dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Release/net11.0/Hexalith.EventStore.Contracts.Tests.dll -class Hexalith.EventStore.Contracts.Tests.Packaging.ContractsConsumerAuthoritySurfaceTests` passed in 504.187 seconds (`authcheck.summary`). `git diff --check` passed. No outstanding findings in the affected selections. Verification used focused reruns of failing selections. The separate standalone owner job and all-source supporting dependency graph are outside this local result.


## Code Review

### 2026-12-24

**Code review complete.** 0 `decision-needed`, 7 `patch`, 0 `defer`, 0 rejected.

Level: `medium` | Mode: `change` (`sharded`, 16 clusters, `7bfef891e..7642e92e5`, 39 files, 1367 LOC) | Cleanroom: `false` | Coverage: 39/39 files (`two-pass-core`, `two-pass-admin`, `two-pass-integration`, `two-pass-seam`).

- [x] [Review][Patch] Include `CreateSyntheticTenant` (`create-synthetic-tenant`) in `TenantProvisioningGuard.IsCreation` so gateway, SDK client, and replay reject reserved `system` targets before catalog lease and actor activation (high) [src/Hexalith.EventStore.Contracts/Identity/TenantProvisioningGuard.cs:29-31]
- [x] [Review][Patch] Transcode UTF-16LE JSON bodies in `AdminTenantAuthorizationFilter.HasUnambiguousBodyTenantAsync` so `application/json; charset=utf-16` returns HTTP 400 `tenant-id-reserved` for reserved names and admits valid neighbors instead of HTTP 403 (medium) [src/Hexalith.EventStore.Admin.Server/Authorization/AdminTenantAuthorizationFilter.cs:126-148]
- [x] [Review][Patch] Register `GeneratedRouteCatalogFilter` before `[ApiController]` `ModelStateInvalidFilter` (`Order = -2001`) so malformed or incomplete `CreateTenant` bodies do not preempt scope and reserved-tenant preflight (medium) [src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs:20,82-92]
- [x] [Review][Patch] Defer `GeneratedRouteCatalogFilter` body-shape rejection until after `ValidateRequestScope` and route reserved-name checking so bad grants return HTTP 403 and reserved routes return `tenant-id-reserved` before `invalid-request` (medium) [src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs:23-58]
- [x] [Review][Patch] Wire fixture fakes and a positive direct-gateway control into `TenantProvisioningLiveSidecarTests` so zero-effect assertions observe the actual gateway host instead of unwired fakes, and align the result record (medium) [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/TenantProvisioningLiveSidecarTests.cs:30-33,70-81]
- [x] [Review][Patch] Tighten `ProjectionDeliveryWriterProtocolTestLeaseTests.ActivateAsync_ForeignLease_PreservesForeignMarkerAndLease` to assert the foreign-lock exception message and zero HTTP requests so DB-selection regressions cannot pass via HTTP 401 (medium) [tests/Hexalith.EventStore.IntegrationTests/Security/ProjectionDeliveryWriterProtocolTestLeaseTests.cs:87-95]
- [x] [Review][Patch] Add direct unit tests for `AdminTenantsController.CreateTenantAsync` provisioning refusal and `AdminTenantApiClient.CreateTenantAsync` mixed-case canonicalization (`"System-1"` -> `"system-1"`) (medium) [src/Hexalith.EventStore.Admin.Server/Controllers/AdminTenantsController.cs:115-118]

#### Rejected

None.

## Review Triage Log

### 2026-12-25 quick review

The baseline diff includes the separate workload retry and concurrent, uncommitted realm admission work. See the [five deferred findings](../../../deferred-work-5-10.md). The patch and checks below use the provisioning implementation at `3678848dcc226053f0bf27465cb0466167d3abcc` as their base.

| Finding | Verdict | Route and evidence |
| --- | --- | --- |
| AC4 · generated MVC response | medium | Patch. The order of the catalog filter puts acquisition before MVC can report a missing name. Preserve the configured validation response after scope and managed ID checks. |
| AC6 · focused textbox | medium | Patch. The Chromium test checks only the host. Fluent renders a separate shadow input and its template does not forward these validation attributes. Check the focused control and correction. |
| AC3 · durable evidence | medium | Patch. The live test exercises the Admin receiver and direct gateway with persisted snapshots. Extend the hosted bootstrap check to the generated API. SignalR, broker and deployment consumers are downstream of dispatch and are not independently observed. |
| AC7 · scope of evidence | medium | Patch the generated positive control with the same hosted check. Reject the broader coverage claim for the other changes. The pinned owner contracts have no run lifecycle command and workload retry belongs to separate work. |
| Run lifecycle stream range | high | Defer. The uncommitted realm reader requests the exclusive lower bound 1 and expects events 1 and 2. The source increments before its first read. |
| Realm projection | high | Defer. The concurrent registration creates a projection with position −1. Configured human admission requires a current grant and no producer in the reviewed host calls Rebuild or Apply. |
| Workload successor recovery | high | Defer. The retry checks the predecessor sequence before loading the pipeline on a receipt miss. The successor event batch advances that sequence before terminal receipt persistence. |
| Workload refusal effects | medium | Defer. SubmitCommandHandler calls EnsureAsync before routing. The activation ledger advances even if the actor subsequently refuses a mismatched predecessor. |
| Workload type layout | low | Defer. WorkloadRetryOutcome and UnavailableResult share their source files with other types in the separate workload change. |

## Verification

### 2026-12-25 review fixes

Verified the story patch against `3678848dcc226053f0bf27465cb0466167d3abcc` in disposable copies. The six changed source and test files matched between Debug and Release. Concurrent realm admission changes in the shared checkout, including other edits in `GeneratedRouteCatalogFilter.cs`, are outside these results. The local verification commands, per-run counts, source hashes and isolated patch are in `artifacts/story-5-10-review-1225/` (`verification.txt`, `reviewed-sources.sha256`, `story-5-10-review.patch`).

- AC4. Both new cases failed before the patch. The generated filter now invokes the host's MVC validation filter for invalid models after checking scope and reserved IDs, before acquiring the catalog. The four focused server classes passed 120/120 in each configuration. Five additional MVC and catalog classes passed 94/94 in Debug.
- AC6. Chromium reported an empty accessible description on the focused input before the patch. The Fluent shadow input now receives the same validation message and invalid state as the host. Chromium verified error announcement metadata, focus, disabled confirmation and correction in both configurations. The Admin page and client passed 88/88 in Debug.
- AC3 and AC7. Two independent Debug runs of `TenantBootstrapHealthTests` passed. The generated Tenants endpoint returned HTTP 400 with `tenant-id-reserved` on `tenantId` for `system` and `SyStEm`. Both refusals preserved all keys and value digests in the private Redis actor, operational and Tenants databases. The same endpoint returned HTTP 202 for `system-1` and the first event appeared in the previously empty stream. The Admin and direct gateway sidecar test passed in both configurations. Admission and isolation passed 16/16 in Debug.

Ran `dotnet build Hexalith.EventStore.slnx -c Release -m:4 -p:UseSharedCompilation=false` with zero warnings and errors. The following Release results use `dotnet tests/<project>/bin/Release/net11.0/<project>.dll` with the class selections recorded in the local log.

| Release selection | Passed | Failed | Declared skips |
| --- | ---: | ---: | ---: |
| Admin abstractions, CLI, MCP, server host and server | 2456 | 0 | 21 |
| Admin UI and browser suites | 1363 | 0 | 2 |
| Service defaults and REST generator suites | 565 | 0 | 0 |
| Contracts guard, gateway client, sample controllers and domain service selections | 248 | 0 | 0 |
| Focused server and live sidecar | 121 | 0 | 0 |

The table counts the browser provisioning case once. The wider test inventory and independent downstream consumers were not all exercised.

### 2026-12-25 main CI and replay recheck

[Main CI 51784516693](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51784516693/job/160091434511) ran on `9cb3ce35058d1a61d85612210992676c8a71bd04` with Tenants v8.2.6. Restore, Release build and unit tests passed, including the package ownership check that failed in [51782920181](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51782920181). The browser project passed 52 with two declared skips. AppHost passed 755, failed two and skipped zero. The job exited 2 before the after-integration hook.

Both failures came from comparing the current module manifest with Platform's read-only EventStore 7.5.1 declaration. The checked-out declaration matches the released manifest at `964bf9c0576b0918533f045e5fd0177106a284df`. The current manifest adds one Memories stream-read POST and four verification inputs. Platform has yet to adopt them. No production permission, dependency or workflow changed.

- `DeterministicTopologyDriftTests.PlatformDescriptor_ReadOnlyComparison_MatchesSharedBindingsAndBoundsPre57Deltas` requires the 7.5.1 SHA-256 digest and exactly one catalog match, `PLAT-004`, for the missing `memories` POST to `/api/v1/streams/read/workload`. A changed snapshot or unused exception fails. Retire this entry when Platform refreshes the declaration.
- `AdminActivityReplayTests.LegacySourcesCannotWaiveReviewDifferences` independently requires the complete grant in the owner manifest and its absence in the released snapshot. It compares all other findings without applying exceptions. The hosted Platform runtime remains unproven.

Local checks use isolated copies of the CI revision with the listed changes only. The concurrent Server test project and route catalog fixture edits are outside this evidence. Commands, counts, CI excerpts and source hashes are in `artifacts/story-5-10-main-9cb3/`. On the original CI revision, the focused Debug selection passed 511/511 with no skips. The replay and correlation regression runs then exposed the additional writes described in Review.

| Verification | Observed result |
| --- | --- |
| `dotnet build Hexalith.EventStore.slnx -c Release -m:4 -p:UseHexalithProjectReferences=false -p:UseSharedCompilation=false` and focused xUnit runs | Zero warnings and errors. 505/505 passed, no skips. Contracts 34, Server 131, live sidecar 1, SDK 163, Admin server 87, Admin UI 88, Chromium 1. This run includes the six replay and regression files. |
| Source-mode `TenantBootstrapHealthTests` and admission and isolation classes | Two independent bootstrap runs passed. All 16 admission and isolation tests passed. The generated endpoint and both replay identifiers returned the field-specific 400 and preserved all three Redis databases. The valid neighbor produced its first event. The sidecar test reads `Completed` from its actor status store in memory. The hosted bootstrap independently checks completion and projected membership. |
| Release `Hexalith.EventStore.AppHost.Tests` | Both CI tests failed before the comparison update and passed afterward. Full project with all nine files passed 757/757, no skips. |
| `dotnet build Hexalith.EventStore.CI.slnx -c Release -m:4 -p:UseHexalithProjectReferences=false -p:UseSharedCompilation=false` | All nine files, zero warnings and errors. 164/164 passed with no skips. Server 103 including both Memories manifest tests, integration 18 including bootstrap, live sidecar 1 and AppHost 42. The selections overlap earlier runs. |

The separate CLI smoke check `aspire wait eventstore --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --timeout 45` exited 17 while dependencies were waiting. The isolated instance was stopped. The passing bootstrap results above use the private Aspire test host with real HTTP, Dapr and Redis.

### Tenants consumer and JSON command binding

The parallel Tenants source build hit MSB3248 on a shared output inside the disposable copy. The same build with `-m:1` succeeded. The first run passed 414/415. `Commands_endpoint_returns_403_when_exact_permission_is_missing` returned HTTP 500. The same binaries returned 403 in isolation. Ten more isolated checks and a fresh 415-test run passed unchanged.

A diagnostic run with the Tenants deployment fixture reproduced the intermittent failure on a different update request. The exception stack starts in MVC's `FormValueProviderFactory.CreateValueProviderAsync` before controller execution. The initial diagnostic copy omitted the relative `deploy` fixture and was discarded. No diagnostics ship in the product.

Before the fix, 12 JSON scenarios in `PlatformCommandModelValidationTests` each accessed the form feature three times. The additional non-JSON test initially expected 415. The existing authenticated fallback returned 401, which the regression test preserves. `CommandsController.cs:34` now applies `JsonCommandBodyAttribute.cs:10` to skip the three form providers for this JSON-only controller. Authorization, body deserialization, MVC validation, and other controllers retain their existing handling.

### Final cross-repository checks

The local evidence directory contains `verified.patch`, `verified-sources.sha256`, and `revision.txt` for the 12 code and test files. All final workspaces verified those files against the same SHA-256 values before building. Counts below describe individual runs and overlap.

| Run | Result |
| --- | --- |
| `body-red-green.txt` | All 15 command binding tests passed with no form access. All 176 related Server tests passed. |
| `solution-final.txt` | Release solution build with no warnings or errors. 704/704 passed with no skips. Contracts 34, Server 270, live sidecar 1, SDK 163, Admin server 87, Admin UI 88, Chromium 1, integration 18 and AppHost 42. |
| `ci-final.txt` | Release CI solution build with no warnings or errors. All 757 AppHost tests passed with no skips, including both failures in main CI. |
| `tenants-diagnostic.txt` and `tenants-checkout.txt` | Tenants v8.2.6 against EventStore source. The 211 command API tests and the broader 415-test selection passed with tracing. A separate clean checkout passed 415/415 without tracing. No skips. Both Tenants builds emitted four CS0618 warnings about the owner's Aspire `AddProject` calls. |

The first post-fix consumer run reported 414/415. The retained output omitted the test name. Its cause remains unknown. The two passing 415-test runs used complete checkouts. A diagnostic copy that outlived its ASP.NET content root was excluded. The initial local script stopped on a renamed log file before testing and was corrected.

### Approval checkpoint

The maintainer approved the local Story 5.10 work and continuation to 5.11 on 2026-12-25. All 12 files matched the reviewed hashes in `verified-sources.sha256`. AC1 through AC6 passed on the EventStore boundaries described above. AC7 passed the final local selections.

**Closure reconciled (2026-12-26).** The 12 reviewed files landed on `main` in `d80cf398225abe91748a49fe1730121accfccd9f` and shipped in `v7.7.0` (`be0745a1d4244dfe2203c498ea8f43d2f1184bad`) with green hosted [CI run 51930816419](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51930816419) (including both previously failing AppHost tests) and green [Release run 51933745300](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/51933745300). The maintainer confirmed closing Story 5.10 `done` on 2026-12-26 on the basis of the direct `main` commit and `v7.7.0` green CI/Release; the separate Tenants UI field-message follow-up remains with the Tenants owner.
