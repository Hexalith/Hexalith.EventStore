---
title: "Verified shared projection dispatch after a partitioned rebuild"
ticket: ""
source: "Hexalith.Conversations/_bmad-output/initiative-conversations/tickets/epic-operational-projection-correctness-and-recovery/tickets/story-enroll-conversations-projection-in-shared-epochs-and-verify-result.md"
status: built
interactive: true
review: medium
baseline_revision: "062e2d883c616e4ac04f3b6b30ece28e7c869020"
---

# EventStore fixes for Conversations Story 16.6

Both reported failures reproduced on the baseline. Verified growth returned `delivery_identity_conflict` and metadata omitted the guard. EventStore now checks a rebuild position token against the selected owner's complete captured event identities. Only the live suffix receives new dispatch checkpoints. No stored format or public signature changed.

## Verification & AC Proof

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| B1 | [Dispatcher](../../src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs#L1002), [checkpoint handoff](../../src/Hexalith.EventStore.Client/Projections/SharedProjectionEpochCoordinator.CapturedIdentity.cs#L69) | `VerifiedPartitionedProjectionTests.VerifiedGrowthAfterPartitionedRebuildFoldsOnlyNewEventsAndConvergesOnRetry` | After restart, 65 captured events and two new events produced two folds. Retry preserved the row and checkpoint at sequence 67, position 201. Paged and legacy inline evidence passed. |
| A1 | [Enrollment](../../src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs#L226), [applied proof](../../src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs#L837) | `DomainProjectionLegacyCoexistenceTests` and both `DispatchAsync` overloads in [the integration tests](../../tests/Hexalith.EventStore.DomainService.Tests/VerifiedPartitionedProjectionTests.cs#L28) | Exact verified epoch owners with reconciliation published a guarded fingerprint. Missing opt-ins and invalid declarations failed enrollment. A guarded exact replay without a live receipt returned `delivery_rebuild_required`. |
| Existing guarantees | [Selection](../../src/Hexalith.EventStore.Client/Projections/SharedProjectionEpochCoordinator.CapturedIdentity.cs#L76), [journal](../../src/Hexalith.EventStore.Client/Projections/SharedProjectionEpochCoordinator.cs#L797) | `VerifiedPartitionedProjectionTests` | Changed history, missing evidence, malformed tokens and discarded owners could not advance. An abort preserved duplicate handling and subsequent growth. |
| Live dispatch | [HTTP handler](../../src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs#L630) | Disposable variant of the guarded abort and retry test, authenticated `POST /project/v2` via ASP.NET TestServer with Dapr and Redis | 1 passed. Used the test host's application identity and a simulated authoritative stream. Verified persisted row, checkpoint and duplicate behavior. |

Built both projects in an isolated source checkout with `dotnet build <project> -c Debug -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/repo/out" -m:4`. Ran each xUnit assembly separately with `dotnet <assembly> -parallel collections -maxThreads <count>`. The focused run passed 33/33. Client passed 2,756 tests (6 threads). DomainService passed 2,118 tests (8 threads) and skipped 8 durable-task cases that require the Platform G-1 runtime fixture. Both projects exited 0 with no build warnings or test failures.

## Review

An independent two-pass review at medium depth found three issues. The fixes reject stale captures after replacement, use the caller-supplied catalog registry for applied proof, and recognize the still-selected paged evidence after abort. Each issue reproduced before its fix. Follow-up review found no remaining in-scope regression. No findings rejected.

The downstream Conversations host, package rollout and Release HP-LIST benchmark remain **NOT VERIFIED**.
