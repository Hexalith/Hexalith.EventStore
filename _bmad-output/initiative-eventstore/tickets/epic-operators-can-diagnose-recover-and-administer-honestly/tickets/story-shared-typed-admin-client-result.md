---
title: "Shared Typed Admin Client"
ticket: 5
status: built
interactive: true
review: medium
baseline_revision: "4b57d94809536f9158393936cd1400ddcf9e5d53"
---

## Verification & AC Proof

Story 7.5 covers the shared Admin HTTP boundary. The R numbers refer to the parent epic. Client paths below start at `src/Hexalith.EventStore.Admin.Abstractions/Client/`. Host and test paths use the corresponding `Hexalith.EventStore.Admin.*` project names.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
|---|---|---|---|
| AC1 — one reusable package | AdminClient.cs:7,68, AdminTransport.cs:60 | AdminClientTests.EveryServerActionHasExactlyOneTypedMapping, `python3 scripts/verify-admin-endpoint-inventory.py` | 72 unique verb/path pairs match the controllers and catalog. Settings retain the deferred capability. |
| AC2 — UI and CLI | UI/Services/AdminUiAdapter.cs:20, Cli/Client/AdminApiClient.cs:41 | Searched commands, pages and UI API wrappers for routes, client creation, HTTP calls, JSON response handling and problem parsing | No duplicate transport mappings. All 27 command files use the shared facets. |
| AC3 — host composition | AdminClientRegistration.cs:12, UI/AdminUIServiceExtensions.cs:154, Cli/Client/AdminApiClient.cs:26 | AdminApiResilienceTests, AdminApiAuthorizationHandlerTests, CLI process smoke | Verified bearer and Dapr handler order, 401 correlation, read retries, cancellation and one attempt per mutation. |
| AC4 — closed typed outcomes | AdminOutcome.cs:4, AdminTransport.cs:146,247,369 | ErrorsRemainBounded, InvalidHealthIsMalformed, MutationRequiresTerminalEvidence, CoordinatorReceiptPreservesEvidence | Missing status cannot imply healthy or active. Confirmed writes require matching durable evidence. Audited 422 failures remain distinct from validation. |
| AC5 — bounded diagnostics | AdminProblems.cs:56,132 | OversizedStreamStopsAtBoundWithoutLosingStatus, PreservesOnlyKnownReasons, AdminApiClientProblemDetailsTests | Read at most 65,537 bytes for a 65,536-byte limit. Reject more than 32 properties, duplicate keys and unknown diagnostics. Preserve the HTTP category and safe IDs. |
| AC6 — invalid input performs zero HTTP calls | AdminInput.cs:75, AdminHealthClient.cs:15, AdminTenantsClient.cs:66 | InvalidInputMakesNoRequests, OpaquePageAndSegmentRoundTrip | No calls for malformed scope, roles, ranges or bodies. Escaped paths and opaque cursors round trip. |
| AC7 — polling or explicit refresh | AdminAuditClient.cs:32, AdminTransport.cs:99,369, UI/Services/AdminReceiptExtensions.cs:13 | AdminMutationAuditHostTests.cs:40, Trigger_PendingReceiptRefreshesWithoutResubmission, DisconnectedMutationShowsRefreshIdentityOnce | Production ASP.NET Core host with in-memory Dapr state returned deferred, failed, pending and reconciled successful evidence. Reads repeated without resubmission. |
| AC8 — compatibility and migration | AdminClientRegistration.cs:12, Cli/Client/AdminApiClient.cs:41, UI/Services/AdminUiAdapter.cs:27 | `tools/public_surface_compatibility.py check 8.2.0`, `tools/verify-release-api-compatibility.py` and package consumer | 96 surfaces, five additive, zero breaking. All 14 package families, negative controls and 14 isolated consumer probes passed against 8.0.0. A separate package-only app resolved AddAdminClient, retrieved the detailed backlog and rejected invalid input locally. |
| AC9 — representative real-host calls | Server.Host.Tests/AdminMutationAuditHostTests.cs:45,107,178,202 | Debug and Release Admin suites, UI.E2E, CLI loopback smoke | Both configurations built with zero warnings and errors. The CLI returned 0 for healthy data and 2 for both 403 and missing status. Three distinct authenticated calls used the declared platform scope. |
| R3 | AdminTransport.cs:99,247, AdminBacklogClient.cs:14 | AdminApiResilienceTests.AmbiguousMutationHasOneAuthenticatedAttempt, PendingAdmissionPreservesDomainValue | One authenticated write. Pending domain evidence remains available. |
| R13 | AdminTransport.cs:32,316 | SnapshotRepresentationIsPreserved, package and public surface gates | Read raw and descriptor-only snapshots. Legacy sidecar responses default to NotConfigured. |
| R14 | UI/AdminUIServiceExtensions.cs:154 | UI host scan and Playwright route smoke | No per-message MVC controllers. The browser exercised the UI host with a fixture HTTP handler. |
| R15 | AdminProblems.cs:132, AdminTransport.cs:148 | NotImplemented501IsTerminalAndNeverRetriedAcrossAdminApiPipeline, BackupImportStreamCommand_SpoofedSuccess_ReturnsErrorAndUnavailableMessage | Deferred operations cannot report success. The CLI reports the local tracking contract. |

## Verification environment

Used `run-with-temp` for an isolated source copy, build outputs, feeds and package consumers. Built the five Admin test projects in Debug with `-p:UseHexalithProjectReferences=true` and ran each test assembly with `dotnet`. Built `dotnet build Hexalith.EventStore.slnx -c Release -m:5 -p:Version=8.2.0` and ran the Release assemblies. Used 8.2.0 only for the local candidate. No package was published.

Each configuration passed 3,695 Admin tests. Abstractions passed 613, CLI 394, Server.Host 178, UI 1,319 and Server 1,191. Server retained 13 DW2 skips for remote metadata and debugging timeouts. Debug Playwright passed 52 tests and retained two DW5 dialog accessibility skips. Release ServiceDefaults passed 237 tests. Release Contracts passed 1,938 tests with two package-inventory skips. The first disposable copy lacked Git metadata for its dependencies. Running the full suite in local clones at the pinned revisions resolved the 17 packaging failures.

Checked the tested Admin sources and tests against the working tree by checksum. The Contracts project file also matched. The release API receipt passed with all controls. The CLI smoke used loopback HTTP. Browser tests ran the local application with the production authentication and Dapr handlers and a fixture backend. A live external Dapr deployment was NOT VERIFIED.

## Review

Three independent two-pass reviews at medium depth covered the shared boundary, CLI and UI, including cross-host contracts. All confirmed findings were addressed. No findings were rejected. Regression checks cover false healthy or active verdicts, mixed backup receipts, failed recovery evidence, omitted tenants, invalid roles, redacted state, ambiguous writes, 401 metadata, false empty reads and pending UI status. Corrected the CLI deferred and 404 fixtures so requests reach the intended handler.

Ruling: Use the existing Admin.Abstractions package for the shared facets — both hosts already depend on it — consumers inherit the Microsoft.Extensions.Http dependency.

Ruling: Require explicit tenant scope on tenant-only list routes — the server rejects an omitted tenant — callers that previously omitted the scope must supply it.

Concurrent commits `1b5a2b2e1` and `b9ab1f7f9` captured the implementation and subsequent fixes on main. The second commit also removed the temporary logs added by the first. The disposable build used baseline `4b57d9480` with the story changes overlaid. The candidate receipt identifies that baseline. The Dapr platform classification for Story 3.18 remains unchanged at `classified-blocked-unresolved`.
