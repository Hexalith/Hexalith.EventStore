---
title: Preserve Stream Identity And Committed Activity Counts
type: bugfix
ticket: 23
created: '2026-12-16'
status: done
baseline_revision: '8a67786a472076ef0cf244c46851719b61f519e0'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 1
context:
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/solution-design-platform-4-17-phase-b-admin-owner-queries.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R3, R16

The operator activity and hot-stream indexes can merge case-distinct streams. Incrementing derived counts from delivery notifications can also reset a stream head after eviction and inflate counts on replay. Publish attributable observations from committed stream evidence.

## Boundaries & Constraints

**Always** preserve canonical tenant and domain normalization and compare aggregate IDs ordinally. Maintain the bounded lists, advisory behavior on the command path and safe retry semantics.

**Never** implement the 5.18 invocation-only Admin read, redesign storage scope keys owned by 5.15, or execute Phase B. Preserve the closed 5.16 and 5.17 records. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected behavior | Failure handling |
| --- | --- | --- | --- | --- |
| R3 | Identity | Case-only aggregate IDs under one canonical tenant and domain | Two distinct recent and hot rows carry their own committed observations | Unattributable legacy rows stay outside the verified generation |
| R16 | Re-entry | Stream is evicted at 7 and committed position 8 arrives | The recent row re-enters at head and count 8. Totals advance by one event | An absent recent row provides zero evidence of stream creation |
| R16 | Replay | Duplicate notification and an older notification after a newer one | Head, counts, timestamp and ranking preserve the newer committed observation | A retried atomic update uses the durable watermark |
| R16 | Cold start | No new-generation data exists | The producer starts from attributed observations. The 5.18 reader can identify unavailable versus populated, partial data | Legacy counts and timestamps cannot establish verified attribution |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs` already reads command status. `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs` emits `CommittedEventSequence` after validating the durable append range. The event persister assigns one logical position per committed event.
- `src/Hexalith.EventStore.Server/Commands/IStreamActivityTracker.cs` defines the advisory seam. `src/Hexalith.EventStore/Commands/DaprStreamActivityTracker.cs` writes recent rows, per-stream information, overviews, optional count rows and hot rows. Gateway links the tracker source.
- `src/Hexalith.EventStore.Admin.Server/Services/DaprStreamQueryService.cs` reads the recent index. `DaprStorageQueryService.cs` reads current storage scope keys. Keep the 5.15 migration boundary.
- `src/Hexalith.EventStore.Server/Projections/DaprProjectionDeliveryStateStore.cs` demonstrates existing Dapr ETag and transaction calls. Confirm conditional creation and multi-key commit against the live provider profile.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.NativeAttempts.cs` observes native sidecar calls. `Integration/NamedProjectionDispatchLiveSidecarTests.SourceGuard.cs` shows real `SubmitCommandHandler` wiring.

## Tasks & Acceptance

**Execution**

- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs` – Capture the baseline on a disposable source copy using the real submission path and native Dapr counters. Use the same workload and measurement boundaries after the correction.
- [x] `src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs` and `src/Hexalith.EventStore.Server/Commands/IStreamActivityTracker.cs` – Supply identity-checked committed status evidence through a compatible tracker seam. Require attributable evidence for verified writes.
- [x] `src/Hexalith.EventStore/Commands/DaprStreamActivityTracker.cs` – Project absolute sequence and count, calculate total increments from a durable per-stream watermark, and commit its advance and dependent rows atomically. Preserve existing storage scope naming and handle first observation, contention and retry.
- [x] `src/Hexalith.EventStore.Admin.Server/Services/DaprStreamQueryService.cs` – Read the producer-owned verified recent generation through the existing query entry point.
- [x] `tests/Hexalith.EventStore.Client.Tests/Commands/DaprStreamActivityTrackerTests.cs` and `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs` – Verify the matrix, transaction replay and safe generation cutover. Assert the event count and sequence from persisted actor events and metadata, then compare persisted index rows and totals.
- [x] Record the 5.18 handoff and the measured profile in this plan.

**Acceptance Criteria**

- R16 – When the same named workload runs before and after the correction, record the warmup, sample size, Dapr operations and command latency distribution. Evaluate a deferred projection only if measured cost warrants delivery, replay and observability changes.
- R3 – When 5.18 consumes activity, its handoff shall identify the verified source, how missing data differs from an empty authorized result and how to withhold legacy rows with ambiguous attribution.

## Implementation Notes

- The regular submission handler matches the already-read completed status to the execution message, correlation, domain, ordinal aggregate ID and returned event count. The status-store lookup provides the tenant scope. The legacy tracker method remains available to existing implementations. The built-in Dapr tracker requires the committed-position method to write observations.
- The transaction advances the per-stream watermark, bounded recent and hot rows, per-stream information and scope totals together. First observation contributes the absolute committed position. Subsequent observations contribute only the watermark difference. Repeated or earlier positions leave all rows and their timestamp unchanged. The projection-position diagnostic continues to check lag. The partial storage overview cannot establish a definitive upper bound on a projection's position.
- Storage overview and hot queries read a producer-owned scope payload. The transaction writes the existing physical storage keys as compatibility mirrors. Legacy writers can overwrite those mirrors during rollback, and the next verified append calculates totals using the isolated payload and watermark. The explicit tenant `all` receives unavailable storage results while the shared physical bucket serves global reads. Its disjoint storage scope keys remain with 5.15.
- Health reports its stream-based metrics as unavailable when the generation is absent. Consistency checks that discover streams fail with unavailable evidence on absence. A present generation with zero authorized matches completes the scan normally, and projection-only checks use their own source.
- The Storage page describes event, stream and tenant counts as observations of indexed data.

### 5.18 handoff

The EventStore producer owns `admin:stream-activity:v2:all` in the configured command status state store. A missing key means the verified source is unavailable. A present key represents an available, bounded observation source, and applying authorized filters can produce a valid empty result. A failed state read makes the source unavailable. The 5.18 owner query needs to carry source availability from the read before pagination. Use the trusted producer observation time for freshness, including after rollback to an older writer. Withhold the unversioned list and any legacy row whose case-sensitive identity cannot be established from its owning stream.

Report activity and storage as partial observations. Recent and hot lists are bounded, and scope totals include streams observed by this producer generation. Event counts describe committed logical positions. Treat retained counts after erasure or incomplete history, snapshot presence and current lifecycle status as unknown until supported by authoritative evidence. The verified storage payload lives at `admin:storage-activity:v2:scope:{scope}` and contains the overview and hot rows. A missing payload leaves the scope unavailable. The watermark `admin:stream-activity:v2:watermark:{tenant}:{domain}:{aggregate}` identifies the producer observation for the exact canonical stream. Withhold compatibility mirrors as a source of verified data since they can contain older writer updates. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

## Plan Change Log

- Review found that a separate storage marker could survive a rollback while legacy writers changed its shared data rows. Keep ordinal identity, the existing storage scope mapping, the committed watermark and the atomic update. Make verified storage observations independent of the legacy row contents. Preserve existing response shapes and identify partial data in operator labels.

## Review Triage Log

Quick review found one high, three medium and one low issue.

| Verdict | Route | Evidence and correction |
| --- | --- | --- |
| High | Design correction | Legacy writers could change overview and hot rows beneath the marker. Give the producer an isolated scope observation and exercise a legacy write after population. |
| Medium | Patch | The existing activity query maps missing source to an empty page. Preserve that response shape while giving health and consistency consumers availability before reporting their results. The existing hot-stream list uses the overview for source status. |
| Medium | Patch | Storage cards described counts as complete totals. Label the figures as observations of indexed streams. |
| Medium | Patch | The first persisted assertions accessed Redis physical keys. Read the stored ranges through their owning Dapr actors and the indexes through the Dapr state API. |
| Low | Patch | The retry branch used logger extensions. Use the repository's source-generated logging pattern. |
| Low | Patch | The deadline test can race with Linux reaping after it opens the descendant's process-state file. Confirm exit through the existing process object when that read fails. |

## Design Notes

Use the already-read command status as the fast path. For example, a durable watermark of 7 and incoming head 8 yield an increment of 1 even when the recent list has dropped the stream. A duplicate or earlier head yields no increment. Scope totals and recent rows come from the current producer generation and cover streams it has observed. A versioned recent key lets the reader identify verified data without importing a legacy list. Legacy storage scope naming and tenant `all` isolation remain with 5.15.

## Verification

Each project below built in a disposable source checkout using `dotnet build tests/Hexalith.EventStore.<project>.Tests/Hexalith.EventStore.<project>.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0`. Test runs used `dotnet tests/Hexalith.EventStore.<project>.Tests/bin/Debug/net11.0/Hexalith.EventStore.<project>.Tests.dll -class Hexalith.EventStore.<project>.Tests.<class>` for each relative class.

| Project | Relative test classes | Passed |
| --- | --- | ---: |
| Client | `Commands.DaprStreamActivityTrackerTests` | 8 |
| Server | `Routing.CommandDispatchDiagnosticsTests`, `Pipeline.SubmitCommandHandlerIdempotencyAdmissionTests`, `Pipeline.SubmitCommandHandlerProjectionActivationTests` | 122 |
| Admin.Server | `Services.DaprConsistencyCommandServiceTests`, `Services.DaprHealthQueryServiceTests`, `Services.DaprStorageQueryServiceTests`, `Services.DaprStorageServiceTests`, `Services.DaprStreamQueryServiceTests` | 111 |
| Admin.UI | `Pages.StoragePageTests` | 15 |
| Server.LiveSidecar | `Integration.StreamActivityLiveSidecarTests` with `HEXALITH_EVENTSTORE_RUN_PERFORMANCE_TESTS=1` | 3 |

All 259 focused candidate tests passed, with zero failures and zero skips. `git diff --check` passed.

### Approval, merge and hosted checks

The maintainer approved [PR #456](https://github.com/Hexalith/Hexalith.EventStore/pull/456) in chat on 2026-12-17. GitHub records the merge by `jpiquot` at 12:01:34 UTC that day. [Merge commit 75c598793](https://github.com/Hexalith/Hexalith.EventStore/commit/75c5987939817905564364114e1e6d39529c888e) includes the PR head as its second parent and preserves all five changed files.

The pre-push check passed on `01e03120fedad4c813106b54391da12817990e28` with 21,760 passed, 60 skipped and zero failures. [PR run 50020909725](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50020909725/job/154193869105) passed Stage 3 but failed Stage 4 in `RunningSelectedBuildIsTerminatedAtItsDeadlineAsync`. Three focused local runs passed. GitHub declined the rerun.

[Main run 50048025991](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50048025991/job/154286964388) on `75c5987939817905564364114e1e6d39529c888e` passed Stage 3 and reproduced the Stage 4 failure. At `DevelopmentRouteCatalogOwnerDeadlineTests.cs` line 100, `stopped.HasExited` was false. AppHost reported 608 passed, one failed and zero skipped. The post-integration checks, including the live activity profile, did not run. Story 7.23 remains open and Story 5.18 stays queued pending green hosted verification.

### Hosted AppHost follow-up

[Hosted run 50048025991](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50048025991/job/154286964388) on `75c5987939817905564364114e1e6d39529c888e` passed 608 AppHost tests and failed one. `RunningSelectedBuildIsTerminatedAtItsDeadlineAsync` reached the post-cancellation assertion at line 100 with `HasExited == false`. Stage 4 exited with code 2, and the post-integration live profile was skipped.

The original assertion failed locally when a Linux subreaper delayed reaping. The observed `sleep` descendant was already in zombie state and returned a `SIGKILL` wait status. The test now checks the same descendant for a terminal process state within a bounded five-second observation window. It retains the six-second build deadline, the running-process precondition and the bounded diagnostics checks.

- `UseHexalithProjectReferences=true MinVerVersionOverride=1.0.0 dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Debug -m:1` passed with zero warnings and errors. The test runner inherited the same variables so the selected Sample build used the same SDK identity as the AppHost.
- `dotnet "$apphost_assembly" -class "$configuration.DevelopmentRouteCatalogOwnerDeadlineTests" -class "$configuration.DevelopmentRouteCatalogOwnerPreparationTests" -class "$configuration.DevelopmentRouteCatalogSampleOwnerPreparationTests" -class "$configuration.DevelopmentRouteCatalogSplitOwnerPreparationTests"` passed 43 tests with zero failures and zero skips. Here `apphost_assembly` is the AppHost test project's `bin/Debug/net11.0/Hexalith.EventStore.AppHost.Tests.dll`, and `configuration` is `Hexalith.EventStore.AppHost.Tests.Configuration`.
- `dotnet "$apphost_assembly" -method "$configuration.DevelopmentRouteCatalogOwnerDeadlineTests.RunningSelectedBuildIsTerminatedAtItsDeadlineAsync"` passed under a Linux subreaper with `DOTNET_PROCESSOR_COUNT=2`. A disposable negative control that killed only the build root failed the descendant assertion and left the observed `sleep` process running until harness cleanup.
- The `SequentialActivityCommandProfile` command below passed locally with Dapr 1.19.3 and a fresh standalone Redis 6.2.21 container. All 200 sampled commands completed and persisted readback passed. The hosted profile and green hosted CI on a revision containing the test fix are pending. Story 7.23 stays in review and 5.18 stays queued.

### Observed Redis profile

`eventstore-7.23-redis-live-sequential` used disposable Debug source copies, .NET SDK 11.0.100, Dapr runtime 1.19.3, `Dapr.Client` 1.19.1 and standalone Redis 6.2.21. The baseline was `8a67786a472076ef0cf244c46851719b61f519e0` with measurement instrumentation. Each run used fresh fixture state, one tenant, four streams in fixed round-robin order and one event per command. The sample covered 200 sequential submissions after 16 warmup submissions. Native counter snapshots bracketed the sample, and per-command timings bracketed the handler call. Command construction, bounded actor readback and Dapr index reads ran outside the timed calls.

Both profile arms passed using `HEXALITH_EVENTSTORE_RUN_PERFORMANCE_TESTS=1 dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -method Hexalith.EventStore.Server.LiveSidecar.Tests.Integration.StreamActivityLiveSidecarTests.SequentialActivityCommandProfile -showLiveOutput`.

| Command latency (ms) | Baseline | Candidate |
| --- | ---: | ---: |
| Min | 26.724 | 23.453 |
| Median (p50) | 45.178 | 41.533 |
| p95 | 60.618 | 54.382 |
| p99 | 71.237 | 60.356 |
| Max | 77.205 | 67.849 |

| Observed fixture counter | Baseline | Candidate |
| --- | ---: | ---: |
| Native gRPC `GetState` | 1,400 | 1,000 |
| Native gRPC `SaveState` | 1,400 | 200 |
| Native gRPC `ExecuteStateTransaction` | 0 | 200 |
| Native gRPC state RPCs per command | 14 | 7 |
| SDK HTTP actor method calls | 400 | 400 |
| SDK HTTP actor state gets | 7,700 | 7,700 |
| SDK HTTP actor state transactions | 1,000 | 1,000 |
| Caller actor HTTP `ProcessCommandAsync` | 200 | 200 |
| Caller actor HTTP other actor calls | 200 | 200 |
| App callbacks for actor methods | 400 | 400 |

The candidate halved native state RPCs per command. Median fell 3.645 ms and p95 fell 6.236 ms in this paired local comparison. The synchronous producer meets this measured profile. The profile covers one sequential client on standalone Redis.

The live correctness tests confirmed conditional creation and stale ETag rejection with atomic companion writes on standalone Redis. Owning actor reads and persisted events matched a final observed head of 8 after eviction at 7, 10 events across three streams, separate case-distinct rows and unchanged values after replay. A focused rollback regression overwrote the compatibility rows after generation population and confirmed the verified totals on the next append. Other providers require the same conditional and atomic transaction guarantees.

The paired profile and live correctness logs are in `~/.cache/eventstore-7.23/` under the `review-profile-` prefix.

### Review patch verification (2026-12-17)

All 23 `[Review][Patch]` items were implemented and verified locally after building each target test project with `UseHexalithProjectReferences=true MinVerVersionOverride=1.0.0 dotnet build tests/Hexalith.EventStore.<project>.Tests/Hexalith.EventStore.<project>.Tests.csproj -c Debug -m:1`:

| Project | Relative test classes | Passed |
| --- | --- | ---: |
| Client | `Commands.DaprStreamActivityTrackerTests` | 20 |
| Server | `Routing.CommandDispatchDiagnosticsTests`, `Pipeline.SubmitCommandHandlerIdempotencyAdmissionTests`, `Pipeline.SubmitCommandHandlerProjectionActivationTests`, `Actors.IdempotencyExecutionFenceConsolidationTests` | 142 |
| Admin.Server | `Services.DaprConsistencyCommandServiceTests`, `Services.DaprHealthQueryServiceTests`, `Services.DaprStorageQueryServiceTests`, `Services.DaprStorageServiceTests`, `Services.DaprStreamQueryServiceTests` | 120 |
| Admin.UI | `Pages.StoragePageTests` | 15 |
| AppHost | `Configuration.DevelopmentRouteCatalogOwnerDeadlineTests`, `Configuration.DevelopmentRouteCatalogOwnerPreparationTests`, `Configuration.DevelopmentRouteCatalogSampleOwnerPreparationTests`, `Configuration.DevelopmentRouteCatalogSplitOwnerPreparationTests` | 43 |
| Server.LiveSidecar | `Integration.StreamActivityLiveSidecarTests` with `HEXALITH_EVENTSTORE_RUN_PERFORMANCE_TESTS=1` | 4 |

All 344 focused tests passed with zero failures and zero skips. Solo `SequentialActivityCommandProfile` (`-method ...SequentialActivityCommandProfile -showLiveOutput`) completed 200 samples after 16 warmup calls on live Dapr + Redis with `GetState=1000`, `SaveState=200`, `ExecuteStateTransaction=200` (7 native gRPC state RPCs/command), `min=23.242`, `p50=46.375`, `p95=71.787`, `p99=89.264`, `max=96.779` ms, and passed live Admin query readback through `DaprStreamQueryService` and `DaprStorageQueryService`. `git diff --check` passed.

### Green hosted CI closure (2026-12-18)

- [PR #458](https://github.com/Hexalith/Hexalith.EventStore/pull/458) (`affcf46dd01d0fab097703b2a5df00dee43e6334`, pre-push `python3 references/Hexalith.Builds/check.py`: 21 suites, 21,804 passed, 60 skipped, 0 failed) merged into `main` by `jpiquot` on `2026-12-17T19:25:02Z` as commit `23acd54c4203144349dd2f1420439092823d0eb9`.
- [PR #459](https://github.com/Hexalith/Hexalith.EventStore/pull/459) (`bc48e9e192688d6966bd3de9e5daa7de0ea2bfb9`, pre-push `python3 references/Hexalith.Builds/check.py`: 21 suites, 21,804 passed, 60 skipped, 0 failed) retired stale Platform bounded exceptions `PLAT-001`, `PLAT-002`, and `PLAT-003` after the `references/Hexalith.Platform` update and merged into `main` by `jpiquot` on `2026-12-18T10:08:14Z` as commit `946688d8e2aa177e9117d54c9eef52fb5dbe836a`.
- [Main CI run 50272956329](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50272956329) on exact commit `946688d8e2aa177e9117d54c9eef52fb5dbe836a` completed green (`success`, 35m 7s) across Stages 1–4 and the post-integration hook:
  - Stage 1 guard, Stage 2 Release build, Stage 3 unit tests, and Stage 4 integration (`Admin.UI.E2E` and `AppHost.Tests` 609/609 including `DevelopmentRouteCatalogOwnerDeadlineTests` and `DeterministicTopologyDriftTests`) all passed.
  - Post-integration `Hexalith.EventStore.Server.LiveSidecar.Tests`: 365 passed, 0 failed, 15 skipped — all 4/4 `StreamActivityLiveSidecarTests` (`CommittedActivitySurvivesCaseDistinctionEvictionAndReplay`, `PostPopulationLegacyMirrorOverwritesDoNotContaminateVerifiedStorageQueriesOrNextAppend`, `ConditionalStateTransactionRejectsPartialWrites`, and `SequentialActivityCommandProfile`) passed.
  - Post-integration `payload-lifecycle` (63 passed, 0 failed, 15 skipped), `kubernetes-crypto` (15 passed, 0 failed), and `integration-parallelization` (1 passed, 0 failed) all passed.
- Story 7.23 is marked `done`, unblocking Story 5.18. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.


## Code Review

### 2026-12-17

> **Code review complete.** 5 `decision-needed` resolved (3 → `patch`, 1 → `defer`, 1 → rejected), 23 `patch`, 3 `defer`, 7 rejected.

- [x] [Review][Patch] `SubmitCommandHandler.HasCommittedStreamSequence` silently drops verified stream tracking for mixed-case `Domain` [src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs:964-975]
- [x] [Review][Patch] `DaprStreamActivityTracker.TrackCommittedAsync` rethrows non-caller `OperationCanceledException` (Dapr timeout), failing an already-committed command [src/Hexalith.EventStore/Commands/DaprStreamActivityTracker.cs:57-60]
- [x] [Review][Patch] `SubmitCommandHandler` falls back to legacy `TrackAsync` even for contradictory or non-`Completed` status records (Decision 1 → A: restrict fallback to identity-matched `Completed` records lacking `CommittedEventSequence`) [src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs:733-754]
- [x] [Review][Patch] `DaprStorageQueryService.ReadVerifiedScopeAsync` omits tenant canonicalization and validation [src/Hexalith.EventStore.Admin.Server/Services/DaprStorageQueryService.cs:58-66]
- [x] [Review][Patch] `DaprStorageQueryService.GetHotStreamsAsync` throws `ArgumentNullException` if `VerifiedStreamStorageScope.HotStreams` is null [src/Hexalith.EventStore.Admin.Server/Services/DaprStorageQueryService.cs:54-55]
- [x] [Review][Patch] `DaprStreamActivityTracker` retries deterministic failures without backoff/jitter and omits `ConsistencyMode.Strong` on `FirstWrite` [src/Hexalith.EventStore/Commands/DaprStreamActivityTracker.cs:22-23]
- [x] [Review][Patch] `DaprStreamQueryService.ReadRecentActivityAsync` omits `ConsistencyMode.Strong` [src/Hexalith.EventStore.Admin.Server/Services/DaprStreamQueryService.cs:177-179]
- [x] [Review][Patch] Live integration tests read raw Dapr keys instead of exercising `DaprStreamQueryService` and `DaprStorageQueryService` (Decision 3 → A: reference `Admin.Server` and verify live Admin query readback) [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs:73-112]
- [x] [Review][Patch] Unchecked `/proc/{pid}/stat` indexing in `DevelopmentRouteCatalogOwnerDeadlineTests.HasStopped` [tests/Hexalith.EventStore.AppHost.Tests/Configuration/DevelopmentRouteCatalogOwnerDeadlineTests.cs:126-128]
- [x] [Review][Patch] `catch (IOException) when (process.HasExited)` in `HasStopped` aborts wait loop on teardown race [tests/Hexalith.EventStore.AppHost.Tests/Configuration/DevelopmentRouteCatalogOwnerDeadlineTests.cs:131-134]
- [x] [Review][Patch] Legacy storage-key withholding tests only match `ConsistencyMode.Strong` [tests/Hexalith.EventStore.Admin.Server.Tests/Services/DaprStorageQueryServiceTests.cs:45-66]
- [x] [Review][Patch] Projection-position consistency check loop has no test observing lag-only reporting and absence of `admin:storage-overview:*` read [tests/Hexalith.EventStore.Admin.Server.Tests/Services/DaprConsistencyCommandServiceTests.cs:858-904]
- [x] [Review][Patch] `StoragePageTests` substring assertion `"Tenants"` masks the `"Observed Tenants"` label and tooltip change [tests/Hexalith.EventStore.Admin.UI.Tests/Pages/StoragePageTests.cs:45]
- [x] [Review][Patch] `DaprStreamActivityTracker.TrackCommittedAsync` `newEventsAppended <= 0` guard is unpinned [tests/Hexalith.EventStore.Client.Tests/Commands/DaprStreamActivityTrackerTests.cs:117-122]
- [x] [Review][Patch] `DaprStreamActivityTracker.TrackCommittedAsync` cancellation propagation is untested [tests/Hexalith.EventStore.Client.Tests/Commands/DaprStreamActivityTrackerTests.cs:50-69]
- [x] [Review][Patch] `DaprStreamActivityTracker.RequireETag` missing-ETag fail-closed guard is untested [tests/Hexalith.EventStore.Client.Tests/Commands/DaprStreamActivityTrackerTests.cs:234-241]
- [x] [Review][Patch] `DaprStreamActivityTracker` hot-streams list cap (`MaxHotEntries = 100`) is untested [tests/Hexalith.EventStore.Client.Tests/Commands/DaprStreamActivityTrackerTests.cs:76-82]
- [x] [Review][Patch] `DaprStreamQueryServiceTests` lacks a test for case-distinct aggregate IDs in `VerifiedRecent` [tests/Hexalith.EventStore.Admin.Server.Tests/Services/DaprStreamQueryServiceTests.cs:76-160]
- [x] [Review][Patch] `StreamActivityLiveSidecarTests` lacks a post-population legacy-overwrite live test and `SequentialActivityCommandProfile` falls back to `LegacyRecentKey` [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs:61-62]
- [x] [Review][Patch] `StreamActivityIndexKeys.VerifiedStorageScope` lacks input validation (Decision 5 → A: add `ArgumentException.ThrowIfNullOrWhiteSpace(scope)` only, keeping watermark key internal) [src/Hexalith.EventStore.Admin.Abstractions/Models/Streams/StreamActivityIndexKeys.cs:12]
- [x] [Review][Patch] `DaprStorageQueryService` dropped missing-index diagnostic logging on overview and hot-streams reads [src/Hexalith.EventStore.Admin.Server/Services/DaprStorageQueryService.cs:41-66]
- [x] [Review][Patch] `IStreamActivityTracker.TrackCommittedAsync` default implementation forwards invalid zero/negative counts to `TrackAsync` [src/Hexalith.EventStore.Server/Commands/IStreamActivityTracker.cs:35-44]
- [x] [Review][Patch] `StreamActivityLiveSidecarTests` replay check reuses `atEight.Timestamp` instead of verifying timestamp preservation against a newer replay timestamp [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs:99-107]

- [x] [Review][Defer] `DaprStreamQueryService.ReadRecentActivityAsync` relies on concrete-type downcasting for availability detection [src/Hexalith.EventStore.Admin.Server/Services/DaprStreamQueryService.cs:161-165] — deferred (Decision 2 → B): no decorators exist on `IStreamQueryService` today and Story 5.18 replaces direct Admin state reads with EventStore owner queries carrying explicit source status.
- [x] [Review][Defer] Missing stream activity tracking on idempotency unknown-outcome reconciliation [src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs:336-383] — deferred: pre-existing gap in `reconcileUnknownOutcome` not introduced by Story 7.23; adding status reads/tracking impacts reconciliation latency and fence budget, and streams self-heal on next mutation via absolute watermark.
- [x] [Review][Defer] Admin UI partial-filter `Observed Events` mismatch and unaligned `Total Events` labels on Health/Index pages [src/Hexalith.EventStore.Admin.UI/Pages/Storage.razor:67-70] — deferred: pre-existing UI display inconsistencies outside Story 7.23's diff (`Health.razor` and `Index.razor` were not modified here, and `Storage.razor`'s partial-filter event aggregation predates this change).

#### Rejected

- **Missing verified scope key while a watermark exists (`TotalStreamCount = 0` with non-empty `HotStreams`)** (`low`, rejected via Decision 4 → B): Normal operation writes watermark and scope keys atomically; guarding only the first append after out-of-band partial key deletion still breaks on the second stream and provides false safety.

- **Global opt-in of performance tests across `Hexalith.EventStore.Server.LiveSidecar.Tests` in CI** (`low`, rejected): `SequentialActivityCommandProfile` is the only `[DaprPerformanceFact]` in that assembly and `run_dotnet_test` enforces `--fail-skips on`, so splitting it adds CI complexity and overhead to guard a hypothetical future benchmark.
- **Introducing `admin:storage-activity:v2:scope:{scope}` vs Story 5.15 storage scope key contract** (`false`): Story 5.15 owns disjoint global-vs-tenant-`"all"` scope key partitioning (preserved here via `{scope}` and withholding literal `"all"`), and the isolated v2 scope payload was explicitly adopted in the Plan Change Log to prevent rollback contamination from legacy writers.
- **Eviction test uses hardcoded `MaxRecentEntries = 1000` with 998 synthetic rows instead of a configurable small cap** (`low`, rejected): The real `MaxRecentEntries = 1000` eviction path is verified in both unit and live tests; adding a test-only cap configuration option would add unnecessary production API surface.
- **Equating `EventCount` to `committedSequence` and writing `HasSnapshot: false` / `SnapshotAge: null`** (`false`): No production writer anywhere in `src/` ever wrote `HasSnapshot: true` or non-null `SnapshotAge`, and reporting observed committed logical positions while treating erased counts and snapshot presence as unknown is the approved design in AD-29 and the 5.18 handoff.
- **Performance profile uses sequential single-client Debug workload without contention or latency assertions** (`false`): Matches AC3 and is explicitly scoped in the plan as one sequential client on standalone Redis; asserting wall-clock millisecond thresholds in shared CI would flake.
- **Diff includes consumer, UI, CI, and AppHost deadline test changes beyond the verbatim Story 7.23 tracker summary** (`false`): Every file corresponds to a required review-triage fix, CI wiring for Story 7.23's live profile, plan deliverables, or the Stage 4 hosted-CI blocker documented in the plan.
