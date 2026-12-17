---
title: Preserve Stream Identity And Committed Activity Counts
type: bugfix
ticket: 23
created: '2026-12-16'
status: in-review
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
