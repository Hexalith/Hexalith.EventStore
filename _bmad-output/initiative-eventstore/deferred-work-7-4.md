# Story 7.4 deferred work

## Deferred from: code review of story-honest-deferred-admin-operations-plan (2026-12-19)

- History reads omit the required tenant (high) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:311] [src/Hexalith.EventStore.Admin.UI/Pages/Compaction.razor:205] [tests/Hexalith.EventStore.Admin.UI.Tests/Pages/BackupsPageTests.cs:196] — Both loaders send null, even after selecting a tenant. HTTP tests returned 403 unscoped and 200 with tenantId=tenant-a on both routes. The substitute-based tests hide this pre-existing break in the retained feature. The unscoped reads predate this commit. Resolve in a focused follow-up before accepting retained history.
- Cancelled export can still download (medium) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:516] — Cancel stays enabled. Dismissal leaves the operation token live and a late success can download and close a subsequently opened dialog. The existing export workflow lacked in-flight cancellation. Follow up separately on the implemented operation.
- Null history becomes false empty history (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminBackupApiClient.cs:37] — Both clients coalesce null to an empty list. A malformed response can falsely report no historical records. The prior job clients already mapped null to empty. Address with the retained history fix.
