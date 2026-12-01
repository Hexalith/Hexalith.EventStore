---
title: '4.16 Path C1 wire-level AC6 lost-ack fault proxy and BenchmarkDatasetBuilder alignment'
type: 'feature'
created: '2026-12-01'
status: 'done'
route: 'dispatch'
story_key: '4-16-append-write-once-conformance-through-enforced-envelope'
baseline_commit: '44ad97a1955be5d99a41229da462b86bd7d8341f'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-4-context.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-4-16-append-write-once-conformance-through-enforced-envelope.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 4.16's live PostgreSQL suite (`44ad97a19`) covers AC6 only via idempotent replay rather than a real `daprd`-to-PostgreSQL post-commit lost acknowledgement, leaving `AggregateActor.InspectEventBatchSaveFailureAsync` unproven on the live wire path. Separately, `BenchmarkDatasetBuilder` writes PascalCase `AggregateMetadata` with `StateRevision = 0`, which the Path C1 PostgreSQL trigger rejects (`P0001`).

**Approach:** Route `PathC1PostgresqlLiveFixture` through an in-process PostgreSQL v3 loopback TCP fault proxy to prove AC6 post-commit lost-ack recovery and unavailable-readback fail-closed behavior over real `daprd` + PostgreSQL, and update `BenchmarkDatasetBuilder` to emit and validate camelCase `AggregateMetadata` with `StateRevision = 1`.

## Boundaries & Constraints

**Always:** Keep zero application SQL, DB drivers, or credentials in `src/`. Put each new C# type in its own `.cs` file. Keep the TCP proxy transparent when disarmed and reset/disarm it in `ResetTestState()` and `finally` blocks. Verify live PostgreSQL tests with fresh post-restart owning-actor readback. Keep `sprint-status.yaml` at `review` and `G-APPEND` `FAIL/BLOCKED`.

**Never:** Modify `AggregateActor.cs` or `AggregateMetadata.cs` signatures/defaults unless a verified defect is uncovered and escalated. Never weaken `PathC1PostgresqlTriggerSql.cs` or add Dapr resiliency retries. Never set `StateRevision = aggregate.Events.Count` (initial Path C1 insert requires `1`). Never claim AC5/AC8/AC9/AC11 or `G-APPEND` closure.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Disarmed proxy | Normal Path C1 tests | Transparent PG v3 TCP relay; all 10 existing tests pass | N/A |
| Lost commit ack, healthy readback | Armed for `targetActorId`; PG commits `Multi` batch (`:events:` + `event_batch_commit_witness`), returns `'C' "COMMIT\0"`; proxy drops `'C'`/`'Z'`, RST-closes socket, disarms | `InspectEventBatchSaveFailureAsync` verifies pipeline, witness, publication index, and `AggregateMetadata` (`CurrentSequence = 1`, `StateRevision = 1`); actor publishes once, clears witness, returns `Accepted = true` (domain invoker called once) | Transport error recovered once via fresh Dapr readback |
| Lost commit ack, unavailable readback | Armed to drop `COMMIT` ack and subsequent reads for `targetActorId` | `InspectEventBatchSaveFailureAsync` cannot confirm state and fails closed without domain re-invocation or duplicate publication; after disarm, fresh readback confirms single event (`StateRevision = 1`) | Fails closed without accepting or reappending |
| Benchmark seeding | `BenchmarkDatasetBuilder.SeedAsync` (multi-event + snapshot) | Emits camelCase JSON (`"stateRevision":1`, `"currentSequence":N`), passes Path C1 trigger; subsequent `AggregateActor` command advances `StateRevision` `1 -> 2` | Read-back throws `InvalidOperationException` if `StateRevision != 1` |

## Approved Scope Decision

- **AC5 two-host failover harness excluded (Option A):** This spec covers only the live AC6 PostgreSQL v3 wire-level lost-ack + unavailable-readback fault proxy and `BenchmarkDatasetBuilder` Path C1 camelCase `StateRevision = 1` alignment. Two-host AC5 failover-overlap remains deferred in `deferred-work.md`.

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlWireFaultProxy.cs` *(new)* -- Loopback PG v3 `TcpListener` proxy (`127.0.0.1:{proxyPort}` -> `{pgHostPort}`) with transparent relay, one-shot `COMMIT`-ack RST drop scoped to `targetActorId`, optional post-fault readback drop, atomic disarm, and fault counters.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlLiveFixture.cs` (`L101-124, L671-713, L738-783`) -- Start proxy after `StartPostgresAsync`, point `statestore.yaml` to `port={proxyPort}` (`sslmode=disable`), expose proxy, reset in `ResetTestState()`, dispose in `DisposeAsync()`.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs` (`L559-587`) -- Keep replay test; add AC6 wire lost-ack recovery, AC6 wire lost-ack + unavailable-readback fail-closed, and live Path C1 `BenchmarkDatasetBuilder` seed + append tests.
- `src/Hexalith.EventStore.Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs` (`L28, L849-854, L971-974, L1016`) -- Use `new(JsonSerializerDefaults.Web)`, set `{ StateRevision = 1 }` in write and preflight sizing, validate `metadata.StateRevision == 1` on read-back.
- `tests/Hexalith.EventStore.Testing.Integration.Tests/Benchmarking/RecordingActorStateHttpMessageHandler.cs` (`L61`) & `BenchmarkDatasetBuilderTests.cs` (`L246-247`) -- Align to `JsonSerializerOptions.Web`, assert camelCase `"stateRevision":1`, add read-back mismatch test.
- **Do NOT change:** `AggregateActor.cs` (`L1780-1914, L6192-6394`), `AggregateMetadata.cs`, `PathC1PostgresqlTriggerSql.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs` -- Switch `_actorStateJsonOptions` to `new(JsonSerializerDefaults.Web)`, set `StateRevision = 1` in `WriteAggregateAsync` and `ValidateAndOrderDefinition`, and check `metadata.StateRevision != 1` in `ValidatePersistedAggregateAsync` -- Aligns benchmark seeding with Dapr `ActorRuntimeOptions` camelCase and the Path C1 trigger.
- [x] `tests/Hexalith.EventStore.Testing.Integration.Tests/Benchmarking/RecordingActorStateHttpMessageHandler.cs` & `BenchmarkDatasetBuilderTests.cs` -- Use `JsonSerializerOptions.Web`, assert camelCase `"stateRevision":1` in persisted metadata JSON, and test read-back rejection when `StateRevision != 1` -- Verifies unit behavior and prevents regression.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlWireFaultProxy.cs` -- Implement PG v3 loopback TCP proxy with transparent relay, one-shot `COMMIT`-ack drop scoped to `targetActorId` (`:events:` + `||event_batch_commit_witness`), and optional readback-drop mode -- Injects deterministic post-commit wire loss without modifying runtime code.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlLiveFixture.cs` -- Route `statestore.yaml` through the proxy, expose it to tests, and guarantee reset/disposal -- Keeps existing Path C1 tests isolated and unaffected.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs` -- Add AC6 wire lost-ack recovery, AC6 wire lost-ack + unavailable-readback fail-closed, and live Path C1 `BenchmarkDatasetBuilder` seed + append tests with fresh post-restart readback -- Proves both deferred items end-to-end against real `daprd` + PostgreSQL.

**Acceptance Criteria:**
- Given the Path C1 fixture routed through the disarmed proxy, when all 10 existing Path C1 live tests run, then all pass with zero fault injections.
- Given the proxy armed for `targetActorId` `COMMIT`-ack drop, when `ProcessCommandAsync` commits to PostgreSQL and the proxy resets before `CommandComplete`, then `InspectEventBatchSaveFailureAsync` recovers via fresh `daprd` readback (`Accepted = true`, domain invoker count `1`, publish count `1`, witness removed, post-restart `CurrentSequence = 1` and `StateRevision = 1`).
- Given the proxy armed for `COMMIT`-ack drop plus readback drop on `targetActorId`, when `ProcessCommandAsync` runs, then the actor fails closed without re-invoking domain logic or duplicating publication, and post-disarm readback confirms the single committed event (`StateRevision = 1`).
- Given `BenchmarkDatasetBuilder.SeedAsync` targeting live Path C1 PostgreSQL, when seeding a multi-event stream with snapshot and then sending a command via `AggregateActor`, then seeding passes the trigger with `"stateRevision":1` and the next append advances `StateRevision` to `2` on fresh post-restart readback.

## Implementation Notes

- Switched `BenchmarkDatasetBuilder._actorStateJsonOptions` to `new(JsonSerializerDefaults.Web)` so seeded `AggregateMetadata`, `EventEnvelope`, and `SnapshotRecord` payloads match Dapr `ActorRuntimeOptions` camelCase JSON and satisfy the Path C1 PostgreSQL trigger (`stateRevision = 1`, `currentSequence = N`).
- Implemented `PathC1PostgresqlWireFaultProxy` as a standalone single-type PG v3 loopback TCP proxy routed into `PathC1PostgresqlLiveFixture`, using Dapr `||` composite-key delimiters (`||{actorId}||`, `||{actorId}||{actorId}:events:`, `||{actorId}||event_batch_commit_witness`), synchronized `Start()`/`DisposeAsync()`, TCS-gated connection tracking, and best-effort teardown isolation.
- Zero runtime edits were needed in `AggregateActor.cs`, `AggregateMetadata.cs`, or `PathC1PostgresqlTriggerSql.cs`; `AggregateActor.InspectEventBatchSaveFailureAsync` recovered the wire-dropped `COMMIT` acknowledgement cleanly on healthy readback and threw `ActorStateRemediationException` fail-closed on unavailable readback.
- Kept `sprint-status.yaml` at `review` and `G-APPEND` `FAIL/BLOCKED` per the frozen Story 4.16 contract.

## Spec Change Log

## Review Triage Log

| ID | Layer | Verdict | Route | Evidence |
|---|---|---|---|---|
| BH-1 | blind-hunter | low | reject | Step 1.4 Split explicitly requires appending deferred goals without editing or deduplicating existing `deferred-work.md` entries. |
| BH-2 | blind-hunter | false | reject | Rejected per review rule: findings whose fix edits this build's spec are rejected (triage/verification logs are populated in Steps 4–5). |
| BH-3 | blind-hunter | low | reject | `epic-4-context.md` is a Step 1.A.3 compiled cache from planning artifacts; updating `epics.md` is out of scope. |
| BH-4 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:100-113,262-265`: `_activeConnections[connectionId]` is assigned after `Task.Run`, leaking fast-exiting tasks, and `Start()` is unsynchronized against concurrent `Start()`/`DisposeAsync()`. |
| BH-5 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:130-132` and `PathC1PostgresqlTriggerSql.cs:87`: omitting Dapr `||` composite-key delimiters risks substring collisions across actor IDs. (Dropping all target-actor traffic in `ModeDroppingReadbacks` is intentional; `pgx` does not pipeline across `BEGIN`/`COMMIT`.) |
| BH-6 | blind-hunter | low | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:611-632`: `'E'` ErrorResponse to `SSLRequest`/`GSSENCRequest` loops after 1 byte and desyncs; `CancelRequest` closes without half-close `Shutdown(Send)`. Direct 2-line fix. |
| BH-7 | blind-hunter | low | reject | `PathC1PostgresqlWireFaultProxy` is a test-only live-sidecar fixture helper exercised by all 13 live PostgreSQL tests; adding a separate mock-TCP unit suite exceeds a direct correction. |
| BH-8 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlLiveFixture.cs:149-171`: `_wireFaultProxy.DisposeAsync()` inside `finally` is unprotected, so an exception would skip `StopPostgresAsync()` and leak the Docker container and env vars. |
| BH-9 | blind-hunter | medium | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:602-710`: unavailable-readback test uses bare `Should.ThrowAsync<Exception>` and omits `CancellationToken` on `Task.Delay(200)` and witness/dead-letter checks; healthy-readback test omits command `MessageId` match, replay check, and `1 -> 2` continuation. |
| BH-10 | blind-hunter | low | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs`: 8 of the 10 existing Path C1 tests (`AC2`, `AC3`, `AC4`, `AC7`, `AC10`) omit `_fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0)`. |
| BH-11 | blind-hunter | low | patch | Verified at `BenchmarkDatasetBuilderTests.cs:61-68` and `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:718-801`: camelCase JSON assertions cover metadata only (not events/snapshots) and live benchmark test omits seeded envelope identity and snapshot+tail rehydration checks. |
| BH-12 | blind-hunter | low | reject | Pre-existing untouched `CleanupAsync` method; governed erasure is outside benchmark helper scope (Path C1 benchmark runs use disposable DB teardown). |
| EC-1 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:262-265`: shares root cause with `BH-4` (`_activeConnections` assignment race). |
| EC-2 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:268-276`: `CreateLinkedTokenSource(shutdownToken)` runs outside `try/finally`, so `DisposeAsync` disposing `_shutdownCts` can fault a queued task and leak `_activeConnections`. |
| EC-3 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:100-113`: shares root cause with `BH-4` (unsynchronized `Start()` vs `DisposeAsync()`). |
| EC-4 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:130-132`: shares root cause with `BH-5` (undelimited actor-ID matching without `||`). |
| EC-5 | edge-case-hunter | low | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:611-625`: shares root cause with `BH-6` (`'E'` ErrorResponse startup desync). |
| EC-6 | edge-case-hunter | low | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:252-260`: `catch (SocketException)` in `AcceptLoopAsync` loops without backoff delay. Direct 1-line fix. |
| EC-7 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlLiveFixture.cs:149-155`: shares root cause with `BH-8` (unprotected `_wireFaultProxy.DisposeAsync()` in `finally`). |

## Design Notes

- **PG v3 wire framing:** Client sends an untagged `StartupMessage` (`[int32 BE len][payload]`); subsequent frontend/backend frames are `[1-byte tag][int32 BE len][len-4 payload]`. Tracking `"{actorId}:events:"` and `"{actorId}||event_batch_commit_witness"` across frontend `'Q'`/`'P'`/`'B'` frames (cleared on `ReadyForQuery` after `COMMIT`/`ROLLBACK`) handles both simple and `pgx` v5 extended query protocol. Intercepting backend `'C'` (`"COMMIT\0"`) guarantees PostgreSQL committed before `LingerOption(true, 0)` RST.
- **Readback-unavailable mode:** After injecting the `COMMIT`-ack drop, any subsequent frontend frame matching `targetActorId` on any connection triggers an immediate RST until disarmed, driving `InspectEventBatchSaveFailureAsync` into a real transport failure.

## Verification

**Executed (2026-12-01, post-review patched tree on baseline `44ad97a1955be5d99a41229da462b86bd7d8341f`):**
- `dotnet build tests/Hexalith.EventStore.Testing.Integration.Tests/Hexalith.EventStore.Testing.Integration.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors, 2.45s).
- `dotnet exec tests/Hexalith.EventStore.Testing.Integration.Tests/bin/Debug/net11.0/Hexalith.EventStore.Testing.Integration.Tests.dll -class Hexalith.EventStore.Testing.Integration.Tests.Benchmarking.BenchmarkDatasetBuilderTests` — PASS (**12/12 passed**, 0 errors, 0 failed, 0 skipped, 0.224s).
- `dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors, 4.56s).
- `dotnet exec tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Actors.AppendWriteOncePathC1PostgresqlLiveSidecarTests` — PASS (**13/13 passed**, 0 errors, 0 failed, 0 skipped, 42.401s) against live Docker PostgreSQL + `daprd`; `docker ps -a --filter label=hexalith.pathc1.owner` empty (0 leaked containers).
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1` — PASS (0 warnings, 0 errors, 7.73s).
- `git diff --check` — PASS (exit 0).
- **CI run:** Pending PR push and GitHub Actions CI (`sprint-status.yaml` remains `review` and `G-APPEND` remains `FAIL/BLOCKED` until deferred Platform/5.6/5.7/AC5/AC8/AC9/AC11 items close).
