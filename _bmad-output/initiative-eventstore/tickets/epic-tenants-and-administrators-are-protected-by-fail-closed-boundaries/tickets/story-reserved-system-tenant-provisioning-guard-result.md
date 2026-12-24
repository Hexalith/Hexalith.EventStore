---
title: "Reserved System Tenant Provisioning Guard"
ticket: 10
status: blocked
interactive: false
review: "high"
review_model: "session model"
baseline_revision: "17e7a970f1768c7d8d3765ad693722419127ff46"
blocked_at: "2026-12-24"
blocked_reason: "AC7 remains open. Aspire bootstrap and JWT fixtures failed during startup, the Tenants integration build failed catalog qualification and dependency audit checks, and two Tenants offline release controls timed out."
---

## Verification & AC Proof

[Story 5.10](../../../archive-v6/epics.md#story-510-reserved-system-tenant-provisioning-guard) implements the reserved-name part of R9 and NFR2. Source locations below start under `src/Hexalith.EventStore` with the indicated project suffix. Test class names refer to the direct xUnit runs below.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| R9 | `.Contracts/Identity/TenantCanonicalizer.cs:15`, `.Contracts/Identity/TenantProvisioningGuard.cs:9` | `TenantProvisioningGuardTests.ReservedCasePermutationsHaveNoCanonicalOutput` | All 64 ASCII case permutations return `tenant-id-reserved` with no usable ID. |
| NFR2 | `.ServiceDefaults/Routing/TenantProvisioningProblem.cs:12`, `.Admin.Server/Authorization/AdminTenantAuthorizationFilter.cs:62` | `AdminAuthorizationIntegrationTests.ProvisioningRefusalPrecedesSubmission` | HTTP 400, field `tenantId`, message “This tenant ID cannot be used.” No lookup or resource identifier in the refusal. Ambiguous or malformed Admin scope retains HTTP 403. |
| AC1 · one stable support-safe validation code | `.Admin.Abstractions/Models/Tenants/CreateTenantRequest.cs:20`, `.Admin.Server/Controllers/AdminTenantsController.cs:115`, `.Admin.Server/Services/DaprTenantCommandService.cs:102` | `DaprTenantCommandServiceTests.ProvisioningRefusesInvalidTarget` and Admin authorization tests | No Dapr request construction or HTTP call. Direct service refusals use the same code and no operation ID is allocated. |
| AC2 · every available entry point | `.Client/Gateway/EventStoreGatewayClient.cs:430`, `.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs:21`, `/Controllers/CommandsController.cs:157`, `/Controllers/ReplayController.cs:250` | `EventStoreGatewayClientTests.ProvisioningFailsLocally`, `GeneratedCatalogScopePreflightTests`, `PlatformScopeGrantPreflightTests`, `ReplayControllerTests.ReservedCreationArchiveCannotBeSubmittedAgain` | Human, workload and bound clients refuse locally. Server tests reject direct, generated and archived creation before dispatch. No catalog lease for a new reserved create. |
| AC3 · persisted before/after evidence | `.Admin.Server/Authorization/AdminTenantAuthorizationFilter.cs:71`, `/Controllers/CommandsController.cs:157` | `TenantProvisioningLiveSidecarTests.ReservedTargetsDoNotChangeDurableState` | Positive Admin create stored a Dapr receipt for `platform:tenants` and `system-1`. Six authenticated refusals across Admin and the direct gateway left the app-scoped Redis key set, DUMP bytes and per-type actor counts unchanged after each call. No domain invocation, status, publication, topic or dead letter in the fixture. |
| AC4 · normalization-equivalent input | `.Contracts/Identity/TenantProvisioningGuard.cs:61`, `/Extensions/ServiceCollectionExtensions.cs:532`, `.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs:33` | `TenantProvisioningGuardTests`, `GeneratedCatalogScopePreflightTests`, `PlatformCommandModelValidationTests` | Escapes, case variants, UTF-8/UTF-16LE, malformed surrogates, whitespace, confusables, repeated JSON fields and inconsistent addresses covered. Both neighbors proceed. |
| AC5 · legitimate platform bootstrap and internal routing | `.Admin.Server/Services/DaprTenantCommandService.cs:219`, `.Contracts/Identity/TenantProvisioningGuard.cs:29` | `PlatformCommandModelValidationTests`, `TenantProvisioningGuardTests.OtherOperationsRetainTheirStorageContracts`, `TenantBootstrapHealthTests` | A real signed human request from the Admin service enters the gateway as `platform:tenants`. The terminal sees `system` and `system-1` once. The raw storage scope and public bootstrap remain forbidden. The general AppHost bootstrap assertion is NOT VERIFIED because route-catalog readiness blocked fixture startup. |
| AC6 · accessible inline error | `.Admin.UI/Pages/Tenants.razor:246,808`, `.Admin.UI/Services/AdminTenantApiClient.cs:112` | `TenantsPageTests`, `AdminTenantApiClientTests`, `TenantProvisioningBrowserTests` | bUnit verifies zero API calls, no toast and canonical confirmation. Chromium verifies the inline error, ARIA association, disabled action, keyboard focus recovery and correction. The page reported no console or page errors. |
| AC7 · all affected Admin, EventStore, Tenants consumer/source-mode | See execution record | Release solution build, individual assemblies, source-mode integration and browser checks | Blocked by the outstanding checks listed below. No commit or push. |

### Boundary inventory

- Admin compatibility POST `/api/v1/admin/tenants` and the Create Tenant dialog share the Contracts guard. The invocation-only profile gains no route. `rg CreateTenant src/Hexalith.EventStore.Admin.Cli src/Hexalith.EventStore.Admin.Mcp` found no Admin create verb or tool.
- The Tenants owner declares POST `/api/tenants/{tenantId}` and the command in `references/Hexalith.Tenants/src/Hexalith.Tenants.Contracts/Commands/CreateTenant.cs:10`. The generated REST filter checks raw fields before typed binding and compares route and body before catalog acquisition. The SDK and gateway handle the catalog discriminator, short CLR name and qualified aliases. Replay checks authorized archives before creating a new identity. No caller-supplied exception exists.
- **Ruling** — Apply AD-27 to public scope and Admin input. Admin displays and submits the same lowercase ID. Compare the reserved name via the canonicalizer everywhere. Preserve exact owner aggregate addresses, including dots, underscores and case, for already-addressed commands. Reject inconsistent addresses. The owner defines these as case-sensitive IDs of up to 256 characters. Rewriting them would redirect an existing signed command.
- **Owner handoff** — The separate Tenants UI can perform a baseline read before entering the shared gateway client (`CreateTenantFlow.razor`). The EventStore guard covers submission. No reference repository was edited.

## Review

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

### Remaining verification limits

- `dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net11.0/Hexalith.EventStore.IntegrationTests.dll -class Hexalith.EventStore.IntegrationTests.ContractTests.TenantBootstrapHealthTests` exited 1 (1 failed). The general Aspire host reported HTTP 503 with `route-catalog` unhealthy and `configuration-missing`. The projection writer cutover timed out before the test body. `src/Hexalith.EventStore.Aspire/RouteCatalogTopologyGuard.cs:27` explicitly refuses unqualified activation. No readiness or catalog rule was changed.
- The same assembly with `-namespace Hexalith.EventStore.IntegrationTests.EventStore -namespace Hexalith.EventStore.IntegrationTests.Serialization` exited 1 (133 passed, 12 failed). All 12 failures came from `JwtAuthenticationIntegrationTests` fixture startup. Under a new private temp root the fixture requested `DaprComponents/openbao.yaml`, while the AppHost declares `secretstore-openbao.yaml`. The supported `EnableOpenBao=false` development run still timed out on projection writer cutover with degraded health. Neither run reached those 12 assertions.
- `dotnet build tests/Hexalith.Tenants.IntegrationTests -c Debug -m:3 -p:UseHexalithProjectReferences=true -p:UseSharedCompilation=false` from the copied Tenants root exited 1. FrontComposer does not qualify the selected EventStore 7.5.1 catalog. With `-p:HexalithFrontComposerFromSource=false` the build used the pinned FrontComposer package and failed NU1903 on YamlDotNet 18.1.0 in Commons.Aspire. No dependency or audit setting changed. The dedicated Tenants owner topology is NOT VERIFIED.
- `dotnet references/Hexalith.Tenants/tests/Hexalith.Tenants.Contracts.Tests/bin/Debug/net11.0/Hexalith.Tenants.Contracts.Tests.dll` exited 1. After supplying the existing Builds path in the disposable workspace, 2 of 877 tests still failed. `ReleaseArtifactVerificationTests.NormalPublicationPassesOfflineArtifactControls` saw an expired deadline and a 10-second package wait in its Python suite. `PartialReleaseRecoveryWorkflowTests.RecoveryPipelinePassesOfflineDestinationControls` exceeded 15 minutes. Both concern offline publication checks in the reference repository.
