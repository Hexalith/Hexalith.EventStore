---
title: 'Fix Redis transaction rejection qualification'
type: bugfix
ticket: ''
created: '2026-12-06'
status: built
baseline_revision: '8bb9a26a4a65a3de17fdf55abcea911e9d18ea06'
route: oneshot
route_source: auto
risk: low
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
- docs/guides/named-projection-authoring.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** PR #425's required live-sidecar check failed at the Redis projection expiry test because it expected the stale-ETag transaction to leave a model row. The same failure occurs on the unchanged base with Dapr 1.19.3. Dapr 1.19.2 introduced all-or-nothing transaction rejection for standalone Redis.

**Approach:** Qualify the expected persisted outcome according to the actual fixture runtime, with independent cases for normal and expiring writes. Keep the legacy partial-write proof and check that neither runtime reports success. Do not change production behavior, the default `Resumable` profile, runtime pins, workflow checks, or Story 5.5 status.

**Success signal:** Both cases pass against the CI runtime Dapr 1.19.3 and the previous Dapr 1.18.2 runtime. The modern run proves absent model/TTL, an aborted marker, and optimistic conflict. The legacy run proves partial data, original TTL and deadline, a completed marker, and indeterminate refusal. Both preserve the newer guarded bytes on retry.

</frozen-after-approval>

## Implementation Notes

The change is test-only apart from documenting the distinction. Reuse
`DaprTestContainerFixture.ReadObservedDaprRuntimeVersionAsync()` to choose expectations
before inspecting Redis. Require a parseable version. Assert the native
rejection as well as persisted state and the SDK result. Keep the existing
test name for CI filters and case history.

Dapr 1.19.3 returned a gRPC `Internal` wrapper with ETag-mismatch detail
through this fixture. Check the semantic rejection detail rather than assuming
the release notes' generic `Aborted` status applies to this transaction call.
The SDK optimistic conflict, aborted marker, and absent model are asserted separately.

## Plan Change Log

## Review Triage Log

| Verdict | Route | Evidence and correction |
|---|---|---|
| medium | patch | The broad TTL bounds accepted a refresh or an unexpectedly short initial TTL. Compare the legacy model's bytes and declining physical TTL after a separated retry, and bound the original TTL using elapsed wall time. |
| medium | patch | A null rejection callback did not exclude a successful redispatch. Count native transaction calls and require exactly one across both attempts. |
| medium | patch | The legacy Redis error text alone did not identify which key was rejected. Require the exact fixture-owned guarded key in the rejection. |

## Verification

- Build `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj`
  in Release, package mode, with warnings as errors.
- Run the built xUnit assembly's exact Redis transaction method with disposable
  app/Redis state under Dapr 1.19.3 and 1.18.2. Both deadline cases must pass on
  each runtime. Run the containing test class on the CI runtime.
- Run `git diff --check`. The hosted failure is
  [PR #425's live-sidecar job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47636292353/job/146040128513).

The isolated AppHost reported `eventstore` healthy and was stopped. The
disposable Release build passed with zero warnings and errors. The affected
method passed 2/2 on Dapr 1.19.3 and 2/2 on Dapr 1.18.2. The full expiry and
scratch-recovery class passed 60/60 on Dapr 1.19.3 with zero skips.

After review patches, the same selections passed again in a disposable
checkout of current main `ae5cee03aeaa06cf67a4f884087f50349eaea43a`.
The 1.18.2 binary was extracted from the pinned image already defined by
`scripts/legacy_sidecar_runtime.py`. Each run owned its sidecar, Redis key
prefix, and teardown. No CI check or runtime pin was changed.

```bash
project=Hexalith.EventStore.Server.LiveSidecar.Tests
suite="$project.Integration.ProjectionExpiryAndScratchRecoveryLiveTests"
dotnet build "tests/$project/$project.csproj" -c Release -warnaserror -m:1 \
  -p:UseHexalithProjectReferences=false --verbosity quiet
# Select each verified binary using EVENTSTORE_TEST_DAPRD_PATH.
dotnet "tests/$project/bin/Release/net11.0/$project.dll" \
  -method "$suite.UnqualifiedRedisTransactionRefusesSuccessForBothDeadlineAndLegacyPartialExecution"
# Run with the hosted Dapr 1.19.3 binary selected.
dotnet "tests/$project/bin/Release/net11.0/$project.dll" -class "$suite"
git diff --check
```
