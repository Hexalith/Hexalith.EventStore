# Story 7.4 deferred work

## Deferred from: code review of story-honest-deferred-admin-operations-plan (2026-12-19)

- History reads omit the required tenant (high) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:311] [src/Hexalith.EventStore.Admin.UI/Pages/Compaction.razor:205] [tests/Hexalith.EventStore.Admin.UI.Tests/Pages/BackupsPageTests.cs:196] — Both loaders send null, even after selecting a tenant. HTTP tests returned 403 unscoped and 200 with tenantId=tenant-a on both routes. The substitute-based tests hide this pre-existing break in the retained feature. The unscoped reads predate this commit. Resolve in a focused follow-up before accepting retained history.
- Cancelled export can still download (medium) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:516] — Cancel stays enabled. Dismissal leaves the operation token live and a late success can download and close a subsequently opened dialog. The existing export workflow lacked in-flight cancellation. Follow up separately on the implemented operation.
- Null history becomes false empty history (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminBackupApiClient.cs:37] — Both clients coalesce null to an empty list. A malformed response can falsely report no historical records. The prior job clients already mapped null to empty. Address with the retained history fix.

## Remediation on 2026-12-19

The three findings above were resolved during the resumed build. History now requires explicit scope and rejects null responses. Export dismissal cancels the request and invalidates late results. The corresponding page and client tests cover all three cases.

## Unrelated finding from the baseline diff

- source_plan: `_bmad-output/initiative-eventstore/tickets/epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-honest-deferred-admin-operations-plan.md`
  summary: Remove audit suppression from the container publishing property-evaluation tests in a packaging follow-up.
  evidence: The container publishing change `c958f69174833d9ca02f5e7e143e68e95c78e683` added three invocations with `-p:NuGetAudit=false` in `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs`. These predate the Admin change and conflict with repository guidance.
