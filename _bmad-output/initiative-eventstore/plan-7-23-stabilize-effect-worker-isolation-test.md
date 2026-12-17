---
title: Stabilize the effect worker isolation test
type: bugfix
ticket: ''
created: '2026-12-17'
status: built
baseline_revision: '4beaa06bdc61100adb855ae67490b1c6735fe4e6'
route: oneshot
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Stage 3 failed because an effect probe obtained a slot that the test expected to be occupied. Reproduce the failure, identify its cause, and make the worker-isolation test reliably exercise a full effect pool.

When 16 abandoned effect delegates remain active, an extra effect must fail admission promptly. Adapter and control operations must succeed. The process runner must persist `read-worker-exhausted` with no checkpoint advance or retry attempt consumed. The focused test and the DomainService test project must pass locally. Report the hosted CI gate for Stories 7.23 and 5.18.

</frozen-after-approval>

## Implementation Notes

The one-method change fits the oneshot route. `ProcessReadDeadline` starts providers through cancellation-aware `Task.Run`. The original 100 ms timeout could cancel a delegate before entry, after which production correctly freed its slot. In `tests/Hexalith.EventStore.DomainService.Tests/Processes/ProcessReadDeadlineTests.cs`, have the test await entry into all 16 delegates, then cancel their callers while a shared incomplete task holds the slots. Keep every isolation and persisted-state assertion and drain the pool during cleanup. The class already covers synchronous effect blocking and timeout separately.

With the original test and `DOTNET_PROCESSOR_COUNT=1`, the runner parked the source in all three trials. In a disposable copy of the original test, a 250 ms delay before the probe let queued cancellations complete. With `DOTNET_PROCESSOR_COUNT=2`, only four of 16 delegates entered and the extra effect call succeeded, recreating the assertion failure in [GitHub Actions run 49995178906](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49995178906/job/154108004166).

## Plan Change Log

## Review Triage Log

- Low, patched. The initial worker deadline matched the five-second setup watchdog. A delayed test continuation could fault a worker wrapper before the test canceled the callers. Give the worker calls a 30-second safety deadline and cancel pending callers during cleanup.

## Verification

Run the commands within `run-with-temp`, with `project` set to `tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj`. Set `assembly` to the built `Hexalith.EventStore.DomainService.Tests.dll`.

- `dotnet build "$project" --configuration Debug --artifacts-path "$TMPDIR/artifacts" -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity quiet` passed with zero warnings and zero errors.
- `dotnet "$assembly" -method Hexalith.EventStore.DomainService.Tests.Processes.ProcessReadDeadlineTests.EffectSlotExhaustionLeavesControlAndAdapterWorkersAvailable` passed once at the default processor count and three times with `DOTNET_PROCESSOR_COUNT=1`. Each run passed one test with zero skips.
- The first full run with `--artifacts-path "$TMPDIR/artifacts"` exited with code 2 (2,031 passed, 11 failed, 9 skipped). Rerun from a disposable checkout with its standard build layout so source-inspection tests can discover the repository root from the test directory.
- After review, `dotnet build "$project" --configuration Debug -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0 -m:1 --nologo --verbosity quiet` passed in the disposable checkout with zero warnings and zero errors. The same focused command passed once at the default processor count and three times with `DOTNET_PROCESSOR_COUNT=1`.
- `dotnet test --project "$project" --configuration Debug -p:UseHexalithProjectReferences=true -p:MinVerVersionOverride=1.0.0 --no-build --no-restore --stop-on-fail off` passed on the reviewed patch in the disposable checkout with 2,042 passed, zero failed, and nine skipped.
- `git diff --check` passed.
- The hosted run on `4beaa06bdc61100adb855ae67490b1c6735fe4e6` recorded one DomainService failure in Stage 3 and skipped Stage 4. Story 7.23 closure and the Story 5.18 prerequisite still require green hosted checks on the revision containing the fix.
