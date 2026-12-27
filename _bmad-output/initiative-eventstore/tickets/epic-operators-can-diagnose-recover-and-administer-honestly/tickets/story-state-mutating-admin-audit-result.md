---
title: "State-Mutating Admin Audit"
ticket: 3
status: in-progress
interactive: true
review: "medium"
baseline_revision: "c7d391cf719122917ade821866562b61b620a33c"
---

# Story 7.3 — State-Mutating Admin Audit

**In progress, 2026-12-27.** The signed v8.0.0 compatibility gate passed. The previous compatibility blocker is resolved. The original story baseline above is unchanged. The private 8.1.0 package run used `main` at `062e2d883c616e4ac04f3b6b30ece28e7c869020` with the uncommitted story changes. See AC 9 for the remaining coverage limit.

## Verification & AC Proof

Paths below are relative to the named projects. Matrix, Lifecycle, Query and Live refer to `AdminMutationAuditMatrixTests`, `AdminAuditLifecycleConcurrencyCrashTests`, `AdminAuditQueryRedactionIsolationTests` and `AdminMutationAuditLiveSidecarTests`. Requirement IDs refer to the owning epic's Admin scope.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| AC 1 | `Admin.Abstractions/Audit/AdminMutationAuditCatalog.cs:82`, `Admin.Server/Audit/AdminMutationAuditInvocation.cs:27-67` | `AdminMutationAuditInventoryTests.cs:15`, Matrix:41, inventory script | Pass. 72 HTTP actions agree across controllers, metadata and docs. 21 mutations, 46 read-only, five deferred. Four non-HTTP entries are separate. |
| AC 2 | `DaprAdminAuditStore.cs:55-143`, `AdminMutationAuditCoordinator.cs:115-173`, `AdminBackupsController.cs:315-382` | Matrix:47, Lifecycle:161,729,854,876, Live:30,118,197 | Pass. Strong readback precedes dispatch. Distinct names, manifests, workflow actions, long aggregate IDs and literal `all` versus null domains conflict on key reuse. Stable retries preserve identity. |
| AC 3 | `AdminMutationAuditCoordinator.cs:543-627`, `AdminTenantsController.cs:55`, `AdminConsistencyController.cs:108` | Matrix:182,206,233,380,398,422, `AdminMutationAuditHostTests.cs:184`, `TenantProvisioningLiveSidecarTests.cs:101` | Pass. Bounded 400/401/403/413 denials. Invalid roles and empty checks cannot dispatch. Reserved-tenant Admin refusal adds one redacted denial and changes only the global index. Gateway refusals preserve Redis dumps and actor counts. |
| AC 4 | `DaprAdminAuditStore.cs:55-143,483-506` | Matrix:130,159, Lifecycle:892,910,930, `AdminMutationAuditHostTests.cs:260` | Pass. Outage, broken readback, mismatched fence and capacity exhaustion fail closed. Rollback checks tenant, global and open references with a separate bounded timeout. |
| AC 5 | `AdminMutationAuditCoordinator.cs:336-454`, `AdminMutationAuditInvocation.cs:117-204`, `DaprTenantCommandService.cs:213-336` | Matrix:99,253,275, Live:170, `AdminApiClientAuditContractTests.cs:15,44,87,115` | Pass. Persisted failure and cancellation, HTTP 202 indeterminate on lost acknowledgement and terminal-write outage, nonzero CLI exit. An earlier failed submission stays failed on replay after a later admission decision. |
| AC 6 | `AdminMutationAuditCoordinator.cs:476-535`, `DaprAdminAuditEvidenceResolver.cs:263-437`, `DaprAdminAuditStore.cs:538-600` | Lifecycle:344,423,555,590,684,779,910,930, Live:30,170,197 | Pass. Sweeps preserve active leases and safe expired takeover. Only a scoped checkpoint for the same rebuild can confirm completion. Unknown workflow effects remain unresolved. Open records survive retention. A full query index refuses new admission before dropping retained evidence. |
| AC 7 | `DaprAdminAuditStore.cs:158-232`, `AdminAuditRecord.cs:174-215` | Matrix:275, Lifecycle:272,996, Live:30 | Pass. One dispatch in two-host races. Restart retains ETags and attribution. Concurrent reconcilers produce one terminal history. Invalid histories, contradictory outcomes, stale updates and terminal overwrites are refused. |
| AC 8 | `DaprAdminAuditQueryService.cs:64-173`, `AdminAuditController.cs:304`, `AdminAuditCursorCodec.cs:17` | Query:26,126,220,263,305,366, `AdminMutationAuditHostTests.cs:286` | Pass. Tenant index membership precedes shared detail access. Stable query/export, opaque cursors, scope isolation, redaction and safe failures verified. |
| AC 9 | `AdminMutationAuditMatrixTests.cs:41-345`, `AdminMutationAuditLiveSidecarTests.cs:30-260`, `tools/verify-release-api-compatibility.py:573-602` | Runs below | Focused suites, Release build and signed v8 compatibility pass. The 21-action matrix uses substituted business services. Independent live end-to-end business proof for every action is **NOT VERIFIED**. |
| R3 (FR34) | `AdminMutationAuditCatalog.cs:82`, `AdminMutationAuditInvocation.cs:67` | Inventory and 21-action Matrix | Pass for mutation classification and attribution. |
| R5 (NFR1) | `AdminMutationAuditCoordinator.cs:72-112` | Matrix:130,182,206, production-host denials | Pass for Admin authority, no override and fail-closed admission. |
| R6 (NFR2) | `DaprAdminAuditQueryService.cs:116-145` | Query:126, `AdminAuthorizationIntegrationTests.cs:258`, live provisioning | Pass for tenant isolation, canonicalization and denied reads. |
| R15 (NFR15) | `AdminMutationAuditMatrixTests.cs:422` | Deferred and read-only route tests | Pass for the five deferred endpoints and read-only POST exclusions. No UI change. |
| R16 (NFR16) | `AdminMutationAuditLiveSidecarTests.cs:30,118,170,197` | Two Release live runs | Persisted command receipts, admission and workflow decisions, audit records, histories and ETags checked. See limits below. |
| NFR12 | `tools/public_surface_compatibility.py:39-41,164,1791,2630,2820`, `tools/verify-release-api-compatibility.py:552-690`, `scripts/validate-consumer-package-references.py:908,1088` | Signed v8.0.0 gate and consumer runs below | **Pass**. All 14 official baselines authenticated. All 14 assemblies compatible. 96 surfaces, four additive Admin audit GET routes, zero breaking changes and zero proposal exceptions. |

## Executed verification

Used `run-with-temp` with private repository copies, local copies of the declared Builds and Tenants dependencies, and private output/feed directories. The live-test Release copy matched all 33 audit product, test and contract-doc files byte for byte. The compatibility run also verified that the updated gate and baseline files matched the workspace. Unrelated worktree edits were excluded.

- `run-with-temp python3 scripts/verify-admin-endpoint-inventory.py` passed. `dotnet build Hexalith.EventStore.slnx -c Release -m:5 -p:Version=8.1.0` passed with zero warnings and zero errors.
- Debug projects were built individually and run with `dotnet tests/$name/bin/Debug/net11.0/$name.dll`. Admin.Abstractions 579 passed, Admin.Cli 391, Admin.Server.Host 178, ServiceDefaults 237. Admin.Server 1,172 passed of 1,185 with 13 existing DW2 ATDD skips. The focused `-namespace Hexalith.EventStore.Admin.Server.Tests.Audit` run passed 207/207. The canonicalization test now supplies one valid check type and verifies it at dispatch. Empty requests have a separate denial test.
- Contracts 1,938 passed of 1,940 with two package-dependent skips. With `EVENTSTORE_PACKAGE_CONTRACT_DIR` pointing at the fresh packages, `PackagedReminderApiTests`, `TrustedEffectPackageContractTests` and `ProjectionPackageContractTests` passed 3/3 including both skipped cases. Server.Tests ran `Governance.ProtectedIdentifierGuidParserAuditTests`, `Routing.TechnicalHttpCatalogReceiverTests` and `Security.SecretsProtectionTests` via `-class`, 359/359 passed.
- With `live=Hexalith.EventStore.Server.LiveSidecar.Tests`, ran `dotnet tests/$live/bin/Release/net11.0/$live.dll -class "$live.Integration.AdminMutationAuditLiveSidecarTests" -class "$live.Integration.TenantProvisioningLiveSidecarTests"` twice. Both passed 5/5, zero skips. No automatic HTTP retry was logged. Two real daprd 1.19.3 processes shared an app ID and an owned Redis container. The test stopped both hosts and sidecars, restarted Redis with append-only persistence, reconnected two fresh hosts and raced reconciliation. It uses the compatibility HTTP test host with JWTs, a durable test receiver and an explicitly written completion status. This exercises an orderly restart. A forced power loss and a complete production cluster are **NOT VERIFIED**.

### Signed v8 compatibility

The project owner set 8.0.0 as the minimum supported EventStore version for all applications. The signed release at `v8.0.0` maps to `2ecaf16cdea445be8310d0a1666528f8ddfd50a5`. Earlier releases are outside the comparison policy. Existing migration approvals remain historical evidence and cannot authorize new breaking changes on 8.x.

- `python3 tools/public_surface_compatibility.py generate-baselines` rebuilt the six snapshots and Dapr classification from the pinned Git archive. A repeat with `--output-dir "$TMPDIR/baseline"` reproduced the six JSON files byte for byte. `python3 tools/public_surface_compatibility.py check 8.1.0` passed. AC4 reported zero deltas. Existing deferred classifications for stream reader and descriptor bindings remain in effect.
- `python3 tools/pack-release-packages.py "$TMPDIR/packages" 8.1.0 --no-build` produced 14 private packages. `python3 tools/verify-release-api-compatibility.py "$TMPDIR/packages" 8.1.0 --work-directory "$TMPDIR/v8-final"` exited **0**. Catalog hashes, source commits and NuGet.org signatures matched the 14 published 8.0.0 archives. ApiCompat 11.0.100 accepted the compatible control and refused the removed member (CP0002) and renamed parameter (CP0017). All 14 candidate comparisons passed.
- `python3 scripts/validate-consumer-package-references.py "$TMPDIR/v8gate/scratch/baseline" --receipt "$SAVE/v8-consumers.json"` passed for the official 8.0.0 packages. Both 8.0.0 and 8.1.0 runs compiled and exercised 13 isolated library consumers and installed and checked the Admin CLI, with zero project references. With `EVENTSTORE_PACKAGE_CONTRACT_DIR` set to each feed in turn, the three Release contract tests for projections, reminders and trusted effects passed 3/3 on each version. These representative consumers do not establish the migration status of applications outside this repository.
- `run-with-temp python3 -B -m unittest -v tools.tests.test_public_surface_compatibility tools.tests.test_release_api_compatibility tools.tests.test_release_package_contract tools.tests.test_package_consumer_environment` passed 52/52. Negative controls cover the minimum version, mismatched package feeds, an unsupported transitive EventStore dependency, missing historical approvals and new unapproved changes.

Local logs are in `.artifacts/story73-20261227/` including `store-green-full.log`, `server-rerun.log`, `contracts-recheck.log`, `contracts-packages.log`, `live-final-{1,2}.log`, `release-v8.log`, `tests-v8.log`, `consumers-v8-final.log` and `v8-final.log`. The final receipts are `$SAVE/v8-final/receipt.json`, `$SAVE/v8-final/consumer-probes-receipt.json` and `$SAVE/v8-consumers.json`, with `SAVE=$HOME/.local/state/hexalith/story73-20261227`. Disposable feed paths in receipts expire after verification.

## Review

Medium, three independent groups on the session model, spec-blind then spec-checked. Verdict was changes requested. Regression runs reproduced stale lease writes, premature rebuild success, parameter collisions, invalid-input dispatch, missing preflight command evidence, mutable backup replay, corrupt fence convergence and retention eviction. The fixes passed targeted reruns. No review finding was rejected. The signed v8 gate cleared the release blocker.

- Ruling: Use the existing main checkout without committing, as requested. Keep the original result baseline and identify the tested revision separately.
- Ruling: Use 8.1.0 as a private comparison version against the owner-selected 8.0.0 baseline. Only the official baseline signatures were verified. No release candidate was signed or published.
- Ruling: Preserve unresolved evidence when safe replay cannot be proven. This may require operator reconciliation. Index saturation can reject new mutations until capacity becomes available.
- Follow-up: Complete the remaining per-action live business-state proof before sign-off. The current matrix covers all 21 actions with substituted services. The live checks exercise selected production paths.
