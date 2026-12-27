---
title: "State-Mutating Admin Audit"
ticket: 3
status: done
interactive: true
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 1
baseline_revision: "c7d391cf719122917ade821866562b61b620a33c"
---

# Story 7.3 — State-Mutating Admin Audit

**Done with an approved AC9 evidence exception, 2026-12-27.** The maintainer approved closure against [v8.1.0](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v8.1.0) at `9a7bdde3d0a35aca1f08101754628cdf54eaeacf`. AC1–8 passed. All 15 review findings have fixes and regression coverage.

Decision: 2026-12-27 — Accept partial AC9 evidence for this story only. Live tests cover all 21 actions in selected scenarios. The race and restart matrix uses simulated business effects and leaves the audit open. The denial matrix combines insufficient permission with wrong-tenant access. Host tests use in-memory state, and live tests use the compatibility profile with in-process receivers. Direct Redis checks of snapshot contents, tenant event attribution and dead-letter decisions remain diagnostic under [AD-12](../../../architecture-eventstore/architecture-eventstore.md#ad-12---high-risk-verification-requires-persisted-evidence-adopted). Full per-action recovery and isolation through the owning Dapr or actor boundary remain unverified.

## Verification

[Release-commit CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/52120616177/job/161164387555) passed with zero build warnings or errors. The four Admin suites passed 2,339 tests with 13 existing DW2 skips and zero failures. [Server.LiveSidecar results](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/52120616177/artifacts/17981681790) show 380 passed, zero failed and 16 unrelated skips. All 11 relevant tests passed. All 13 [release jobs](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/52123890191) passed. At the tag, `run-with-temp python3 scripts/verify-admin-endpoint-inventory.py` matched all 72 HTTP actions.

### Local verification before release

The local checks below ran on changes above `703ae94951d5c23487a21ee90ded78755875c321`.

The previous matrix used substituted business services. Six new tests in `AdminMutationAuditBusinessStateTests.cs` and the extended backup tests in `AdminMutationAuditLiveSidecarTests.cs` check persisted outcomes through Admin HTTP, Dapr sidecars and Redis.

| Actions | Persisted evidence |
| --- | --- |
| 4 projection actions | Reset, pause and resume preserve the rebuild ID and position. Only an explicit resume of the observed pause may advance it. Bounded replay verifies the completed checkpoint and reconciled audit. |
| 3 storage actions | The actor returns its manual snapshot result over Dapr remoting. Folded state agrees with both job indexes. Policy creation and deletion update tenant and global indexes. |
| 6 tenant actions | All commands use `platform:tenants`. The admitted audit ID addresses command status. The original request correlation ID reaches status and events. Six attributed events and six reconciled histories agree. |
| 3 dead-letter actions | The drain actor persists skip, archive and retry decisions. A retry with the same key returns the original audit and leaves one replay attempt. |
| 2 consistency actions | The scan completes and reconciles. Cancellation changes only the separately seeded pending check. |
| 3 backup actions | Failed admission, a later operator decision and a pending crypto-shredding workflow retain separate evidence. Replaying the admission preserves its original failure. |

The tests relay HTTP to in-process receivers with a fixed route catalog. They use the real TenantAggregate through a fixture invoker, a counter reconstructor, an empty replay stream set and a durable replay sink. The workflow proves a pending decision only. Full cluster operation, actual key destruction and every failure mode on every live service remain outside this evidence. The 21-action matrix separately exercises failures, denials, cancellation, races, ambiguous writes and restart.

Local logs are in `.artifacts/story73-live-proof/`. Run in a disposable copy using `run-with-temp` with `live=Hexalith.EventStore.Server.LiveSidecar.Tests`.

- `python3 scripts/verify-admin-endpoint-inventory.py` matched all 72 HTTP actions. `dotnet build Hexalith.EventStore.slnx -c Release -m:5 -p:Version=8.1.0` passed with zero warnings and errors.
- `dotnet tests/$live/bin/Release/net11.0/$live.dll -class "$live.Integration.AdminMutationAuditBusinessStateTests" -class "$live.Integration.AdminMutationAuditLiveSidecarTests" -class "$live.Integration.TenantProvisioningLiveSidecarTests"` passed 11/11 with zero skips. One startup failed on a Dapr port collision and the unchanged rerun passed. Before the correlation fix, `-method "$live.Integration.AdminMutationAuditBusinessStateTests.TenantLifecycleCommitsAttributedEventsAsync"` failed on the stored command status correlation.
- `dotnet tests/$name/bin/Release/net11.0/$name.dll` with `name=Hexalith.EventStore.$group.Tests` passed for Admin.Server (1,191 passed, 13 existing DW2 skips), Admin.Abstractions (579), Admin.Cli (391), Admin.Server.Host (178) and ServiceDefaults (237).
- With `name=Hexalith.EventStore.Server.Tests`, `dotnet tests/$name/bin/Release/net11.0/$name.dll -class "$name.Projections.ProjectionRebuildCheckpointStoreTests" -class "$name.Actors.AggregateActorManualSnapshotTests" -class "$name.Controllers.AdminStorageCommandControllerTests" -class "$name.Controllers.AdminStorageCommandGatewayScopeTests" -class "$name.Controllers.AdminProjectionRebuildControllerTests" -class "$name.Governance.ProtectedIdentifierGuidParserAuditTests" -class "$name.Routing.TechnicalHttpCatalogReceiverTests" -class "$name.Security.SecretsProtectionTests"` passed 610/610. The content scanner initially flagged two literal checkpoint positions. The fixture now derives the same invalid values from the event position. With `name=Hexalith.EventStore.DomainService.Tests`, `dotnet build tests/$name -c Release -m:5 -p:Version=8.1.0` and `dotnet tests/$name/bin/Release/net11.0/$name.dll -class "$name.VerifiedPartitionedProjectionTests"` passed 15/15.
- `python3 tools/pack-release-packages.py "$TMPDIR/packages-r3" 8.1.0 --no-build`, `python3 tools/public_surface_compatibility.py check 8.1.0` and `python3 tools/verify-release-api-compatibility.py "$TMPDIR/packages-r3" 8.1.0 --work-directory "$TMPDIR/v8-r3"` passed. All 14 signed baselines, assembly comparisons and consumer probes passed. No breaking changes across 96 surfaces. Private receipts are in `$HOME/.local/state/hexalith/story73-live-proof.YHNvTKJr/`.
- With `name=Hexalith.EventStore.Contracts.Tests` and `feed` set to each of `$TMPDIR/packages-r3` and `$TMPDIR/v8-r3/scratch/baseline`, `EVENTSTORE_PACKAGE_CONTRACT_DIR="$feed" dotnet tests/$name/bin/Release/net11.0/$name.dll -class "$name.Packaging.PackagedReminderApiTests" -class "$name.Packaging.TrustedEffectPackageContractTests" -class "$name.Packaging.ProjectionPackageContractTests"` passed 3/3 on each feed.

- With `name=Hexalith.EventStore.Testing.Tests`, `dotnet tests/$name/bin/Release/net11.0/$name.dll -class "$name.Fakes.InMemoryDaprStateClientTests"` passed 1/1. This covers complete rollback on a conflicting second write. The in-memory host previously reported an indeterminate admission because the fake rejected all transactions.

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
| AC 9 | `AdminMutationAuditMatrixTests.cs:41-345`, `AdminMutationAuditLiveSidecarTests.cs:30-260`, `AdminMutationAuditBusinessStateTests.cs`, `tools/verify-release-api-compatibility.py:573-602` | Release CI and local runs | Partial evidence accepted by maintainer on 2026-12-27. See the closure decision above. |
| R3 (FR34) | `AdminMutationAuditCatalog.cs:82`, `AdminMutationAuditInvocation.cs:67` | Inventory and 21-action Matrix | Pass for mutation classification and attribution. |
| R5 (NFR1) | `AdminMutationAuditCoordinator.cs:72-112` | Matrix:130,182,206, production-host denials | Pass for Admin authority, no override and fail-closed admission. |
| R6 (NFR2) | `DaprAdminAuditQueryService.cs:116-145` | Query:126, `AdminAuthorizationIntegrationTests.cs:258`, live provisioning | Pass for tenant isolation, canonicalization and denied reads. |
| R15 (NFR15) | `AdminMutationAuditMatrixTests.cs:422` | Deferred and read-only route tests | Pass for the five deferred endpoints and read-only POST exclusions. No UI change. |
| R16 (NFR16) | `AdminMutationAuditLiveSidecarTests.cs:30,118,170,197` | Two Release live runs | Persisted command receipts, admission and workflow decisions, audit records, histories and ETags checked. See limits below. |
| NFR12 | `tools/public_surface_compatibility.py:39-41,164,1791,2630,2820`, `tools/verify-release-api-compatibility.py:552-690`, `scripts/validate-consumer-package-references.py:908,1088` | Signed v8.0.0 gate and consumer runs below | **Pass**. All 14 official baselines authenticated. All 14 assemblies compatible. 96 surfaces, four additive Admin audit GET routes, zero breaking changes and zero proposal exceptions. |

## Previous verification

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

## Previous review

Medium, three independent groups on the session model, spec-blind then spec-checked. Verdict was changes requested. Regression runs reproduced stale lease writes, premature rebuild success, parameter collisions, invalid-input dispatch, missing preflight command evidence, mutable backup replay, corrupt fence convergence and retention eviction. The fixes passed targeted reruns. No review finding was rejected. The signed v8 gate cleared the release blocker.

- Ruling: Use the existing main checkout without committing, as requested. Keep the original result baseline and identify the tested revision separately.
- Ruling: Use 8.1.0 as a private comparison version against the owner-selected 8.0.0 baseline. Only the official baseline signatures were verified. No release candidate was signed or published.
- Ruling: Preserve unresolved evidence when safe replay cannot be proven. This may require operator reconciliation. Index saturation can reject new mutations until capacity becomes available.
- The per-action live readback follow-up is covered in Verification.

## Review Triage Log

| Finding | Verdict and route | Evidence |
| --- | --- | --- |
| Fence acknowledgement | high, bad_plan | TrySaveFirstWriteAsync returns false for any existing value after DaprException. TryAdmitAsync then deletes the primary even if the linked ID is its own. |
| Discovery and open-index corruption | high, bad_plan | TryAdmitAsync writes the fence ahead of the only sweep index and returns the winner without repairing missing references. AddToOpenIndexAsync also overwrites null or unknown versions. |
| Cancellation during dispatch | high, bad_plan | Projection and storage rethrow after SendAsync starts. The coordinator can terminalize a committed effect as Cancelled. |
| Mutable backup evidence | high, bad_plan | ResolveBackupAdmissionSubmitAsync reads the latest decision as the submission. ResolveBackupAdmissionDecisionAsync accepts any recent decision ID with matching state. Neither proves which request committed. |
| Decision replay | high, bad_plan | SubmitAdmissionDecision maps the current row on a matching HTTP status. Quarantine, decision required and blocked are distinct permitted transitions sharing 409. |
| Decision correlation | high, bad_plan | DaprBackupCommandService copies the prior submission correlation to the decision event. The new live assertion covers actor only. |
| Consistency cancellation | high, bad_plan | A pre-existing Cancelled check satisfies ResolveConsistencyCheckAsync despite CancelCheckAsync rejecting a repeated cancel. |
| Stale terminal indexes | medium, bad_plan | RunSweepOnceAsync drops the open ID after a sync failure. Unresolved stale query entries bypass expiry and can fill the retained capacity. |
| Tenant list and export | high, bad_plan | FilterIndexEntries lacks a tenant check. Both callers fetch shared detail before detecting a foreign entry in a corrupt tenant index. |
| Pending retry actor | high, patch | The actor includes the authenticated subject in its operation key. The coordinator compared only action, scope and fingerprint before permitting another dispatch. |
| Retryable publication | high, patch | AggregateActor can arm a drain on PublishFailed. A true or missing retryability flag cannot justify permanent failure. |
| Dead-letter 503 | high, patch | The actor saves state before scheduling replay. A lost reply surfaces as Unavailable and the classifier treated that code as definitive. |
| Snapshot job replacement | high, patch | A manual-snapshot job at a positive sequence replaces any prior job for that stream and sequence. A recent timestamp cannot bind it to an ambiguous request. |
| Check ID on timeout | medium, patch | TriggerCheckAsync returns its generated ID on post-dispatch TIMEOUT. The controller saved evidence only on success, so the resolver could never locate the scan. |
| Store read timeout | medium, patch | GetRecordAsync forwarded internal cancellation to controllers that intentionally propagate caller cancellation. This bypassed the unavailable response. |

## Plan Change Log

The first quick review found gaps in crash recovery and attribution. The revision retained the original v8 baseline and the rule that uncertain outcomes remain unresolved.

- Kept the live proof, platform routing, original request correlation, snapshot serialization, exact paused checkpoint guard and projection test data correction.
- Moved discovery ahead of the operation fence, proved the winner by readback and repaired stale references before pruning. The open index rejects unsupported versions and null lists. Tenant indexes reject foreign entries ahead of shared reads.
- Classified lost acknowledgements after dispatch as indeterminate. An already cancelled check cannot establish which request cancelled it.
- Committed admission results, receipts and decision events together. Recovery checks the original decision ID, actor, correlation, tenant and request. Live replay tests retain the first result through a later HTTP 409 decision.
- Added first-write transaction support to the in-memory host fixture and tested rollback. The production path also passed with Redis.
- Limits remain for legacy backup rows without receipts and ambiguous cancellations. Recovery leaves them unresolved. If an admission crashes before publishing its operation link, provisional references can occupy capacity until a retry proves a different winner.

The second quick review led to six targeted fixes. Pending dead-letter redispatch requires the original subject and an ambiguous 503 preserves uncertainty. Publication failure remains open unless retryability is explicitly false. A lost manual snapshot response cannot be resolved from a replaceable sequence-based job. Consistency timeouts retain generated check IDs. Audit reads distinguish local timeouts from caller cancellation. The three targeted Debug classes passed 70/70 before Release verification.
