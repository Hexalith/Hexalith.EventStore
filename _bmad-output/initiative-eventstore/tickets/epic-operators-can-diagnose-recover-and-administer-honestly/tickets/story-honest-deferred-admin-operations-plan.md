---
title: 'Honest Deferred Admin Operations'
type: feature
ticket: 4
created: '2026-12-19'
status: built
baseline_revision: '99f471f7ea16836b917bbc5c79bf735bc39be6e4'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/ux-eventstore-2026-07-05/DESIGN.md
  - _bmad-output/initiative-eventstore/ux-eventstore-2026-07-05/EXPERIENCE.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R3, R5, R6, R15

**Problem:** Five deferred Admin.Server endpoints return HTTP `200 OK` with synthetic `deferred-*` IDs (`Success=false`), Admin.UI exposes deferred forms and unflagged Restore/Import dialogs, typed UI/CLI clients swallow `501` or report success, and no closed deferred-capability matrix or Deferred & Backlog view exists.

**Approach:** Define a closed deferred-capability matrix and typed `501 Not Implemented` contract in `Admin.Abstractions`, enforce auth/tenant/validation precedence before `501` with zero downstream calls in `Admin.Server`, hide non-contextual controls while making history and `/deferred` strictly read-only with `"Unavailable in this release."`, and align typed clients, CLI/MCP safety handlers, docs, and inventory tests.

## Boundaries & Constraints

**Always:** Enforce R5/AD-10 auth/authorization and R6/AD-27 canonical tenant scoping plus bounded validation before `501` disclosure. Render exact resource-backed whole string `"Unavailable in this release."` with approved tracking context on visible read-only deferred surfaces (R15/UX-DR22). Perform zero EventStore, DAPR, broker, provider, audit, or background-job mutations on deferred routes (R15/AD-21). Preserve ULID correlation IDs, Fluent UI v5 conformance (no raw form controls or legacy v4 tokens), and one-type-per-file C#. Enforce atomic promotion: matrix/inventory tests must fail if a `501` is removed, a hidden control is enabled, or copy changes without updating the catalog, server, UI, and docs together.

**Never:** Return `200`, `202`, synthetic operation IDs, `Success=false` in `200`, or deferred job records from deferred endpoints. Render deferred forms, file pickers, acknowledgement checkboxes, confirmation dialogs, `"Submit Deferred Request"`, or runnable command-palette entries. Turn denial, cross-tenant, malformed, or oversized requests into `501`, echo submitted content, or leak raw claims/existence. Implement deferred engines or encroach on sibling stories: 7.3 (mutation audit), 7.5 (shared typed client package), 7.14 (full Admin shell migration), 7.15–7.18 (GDPR-1/IAM-1/KIT-1/REST-GEN-HARDENING planning-only), 7.19 (evidence-state integration), 7.20 (full a11y/l10n sweep), 7.21 (crypto-shred docs), or 7.22 (restore posture). Preserve Story 22.7c `POST /api/v1/admin/backups/admissions` (`503`/`DeferredValidation`), implemented `ExportStream`, and implemented snapshot endpoints. Create no new CLI/MCP surface (AD-35).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R3/R15 | Authorized deferred request | Valid bearer, policy (`Admin`/`Operator`), canonical tenant, bounded params on backup create/validate/restore, stream import, compaction, or disabled health history | HTTP `501`, `application/problem+json`, `type=https://hexalith.io/problems/not-implemented`, `detail="Unavailable in this release."`, `reasonCode`, `capabilityId`, `trackingArtifact`, `trackingStory`, ULID `correlationId`; zero downstream/DAPR/audit calls | Never `200`/`202` or synthetic `operationId` |
| R5/R6 | Auth/role/tenant denial | Missing/invalid JWT, wrong policy, missing/cross-tenant/reserved `system` tenant | `401` or `403` via `AdminAuthorizationDenial` before capability disclosure; zero downstream calls | Never `501`; no existence/claim leaks |
| R5/R15 | Oversized/malformed input | Import > 10 MiB (`413`), blank `content`, invalid/overlong `backupId`/`description`/`domain`, >7d health-history range | `413` or `400` ProblemDetails before `501`; zero downstream calls | Never echoes content or returns `501` |
| R15 | UI surfaces & deep links | `/backups`, `/compaction`, `/storage`, `/dapr/health-history` (`501`), `/settings`, `/deferred`, legacy links (`/backups/restore`, `/backups/import`, `/restore`, `/import`, `/backups/create`, `/backups/validate`, `/compaction/trigger`), Command Palette | Hidden actions/forms/dialogs/file pickers/palette entries absent; history & 7.15–7.18 artifacts read-only with exact `"Unavailable in this release."` + tracking context; legacy links resolve to `/deferred` unsupported state | Zero fake jobs, progress, or actionable shells |
| R15 | Non-success & spoofed `Success=true` | `501`, `401`, `403`, `404`, `503`, cancellation, timeout, malformed JSON, or upstream `200` `{Success:true}` on matrix-deferred call | Safe non-success/unavailable mapping preserving focus/selection; CLI prints `"Unavailable in this release."` to stderr + exits `ExitCodes.Error` (2); MCP returns unavailable error; matrix overrides spoofed `Success=true` | Never shows accepted, pending, retrying, or completed |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.Admin.Abstractions/Deferred/` -- New closed matrix (`DeferredCapabilityCatalog`, `DeferredCapabilityEntry`, `DeferredUiDisposition`, `DeferredServerDisposition`, `AdminDeferredOperationProblem`) shared across Server, UI, CLI, MCP, and tests.
- `src/Hexalith.EventStore.Admin.Server/Controllers/` -- `AdminBackupsController.cs` (`TriggerBackup`, `ValidateBackup`, `TriggerRestore`, `ImportStream`), `AdminStorageController.cs` (`TriggerCompaction`), `AdminHealthController.cs` (`GetComponentHealthHistoryAsync` when `!HealthHistoryEnabled`). Return typed `501` after bounded validation via new `AdminDeferredOperationResult.cs` without calling command/query services; remove `"Deferred"` from `IsTypedBusinessOutcome`. Keep `GetBackupJobs`, `ExportStream`, Story 22.7c admissions/crypto-shred, and snapshot endpoints intact. Reuse `AdminAuthorizationDenial` ULID correlation rules.
- `src/Hexalith.EventStore.Admin.Server/Services/` -- `DaprBackupCommandService.cs` & `DaprStorageCommandService.cs`: keep deferred methods side-effect-free with canonical `"Unavailable in this release."` message.
- `src/Hexalith.EventStore.Admin.UI/Services/` -- `AdminBackupApiClient.cs`, `AdminCompactionApiClient.cs`, `AdminHealthHistoryApiClient.cs`, `Exceptions/AdminApiProblemException.cs`: consolidate error parsing into internal `AdminProblemResponseParser.cs`; stop swallowing `501`/`400`/`404`/`JsonException`/`TimeoutException` into `ServiceUnavailableException`; enforce catalog against spoofed `200`/`Success=true`.
- `src/Hexalith.EventStore.Admin.UI/` -- `Resources/AdminResources.resx`, `Components/Shared/DeferredOperationBanner.razor`, `Pages/Deferred.razor`, `Pages/Backups.razor`, `Pages/Compaction.razor`, `Pages/Storage.razor`, `Pages/DaprHealthHistory.razor`, `Pages/Settings.razor`, `Components/CommandPaletteCatalog.cs`, `Layout/NavMenu.razor`, `Layout/Breadcrumb.razor`.
- `src/Hexalith.EventStore.Admin.Cli/` (`Client/AdminApiClient.cs`, `Commands/StubCommands.cs`, `Commands/Backup/Backup{Trigger,Validate,Restore,ImportStream}Command.cs`) & `src/Hexalith.EventStore.Admin.Mcp/Tools/ToolHelper.cs` -- Explicit `501`/deferred safety handling.
- `scripts/verify-admin-endpoint-inventory.py` & `docs/` (`brownfield/api-contracts.md`, `brownfield/component-inventory.md`, `reference/problems/not-implemented.md`, `reference/nuget-packages.md`, `community/roadmap.md`) -- Inventory, reusable component count (`AdminSurfaceDocumentationTests`), and doc alignment.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Admin.Abstractions/Deferred/` -- Add closed matrix covering backup create/validate/restore, stream import, streaming export transport, compaction, disabled health history, Story 22.7c admission gate, dashboard settings, implemented status entries (bounded export, manual snapshot), and planning-only 7.15–7.18 (`GDPR-1`, `IAM-1`, `KIT-1`, `REST-GEN-HARDENING`), plus `AdminDeferredOperationProblem` constants -- Single source of truth for all surfaces.
- [x] `src/Hexalith.EventStore.Admin.Server/Controllers/` & `Services/` -- Add `AdminDeferredOperationResult`, validate bounded params before returning typed `501` on all 5 deferred routes and disabled health-history with zero service calls, update `[ProducesResponseType]` (`501`/`400`, remove `200`/`202` on deferred routes), and align defense-in-depth service messages -- Enforces R3/R5/R6/R15 server boundary.
- [x] `src/Hexalith.EventStore.Admin.UI/Services/` -- Add `AdminProblemResponseParser`, update `AdminBackupApiClient`, `AdminCompactionApiClient`, and `AdminHealthHistoryApiClient` to surface `501`/problem details, distinguish timeout vs cancellation vs malformed JSON, and block spoofed `Success=true` on deferred methods -- Prevents `501` swallowing and fake success.
- [x] `src/Hexalith.EventStore.Admin.UI/` -- Resource-back `"Unavailable in this release."` in `AdminResources.resx`; add `DeferredOperationBanner` (`FluentMessageBar`) and `/deferred` (`Deferred.razor` with `FluentAccordion` for Deferred Operations + 7.15–7.18 Planning Artifacts + legacy deep-link routes); strip deferred buttons/forms/dialogs/file pickers/`"Submit Deferred Request"`/`"Run Compaction"` from `Backups.razor`, `Compaction.razor`, `Storage.razor`, and `CommandPaletteCatalog.cs` while keeping `Export Stream` and read-only history; update `DaprHealthHistory.razor`, `Settings.razor`, `NavMenu.razor`, and `Breadcrumb.razor` -- Satisfies R15/UX-DR22 and Fluent UI v5 rules.
- [x] `src/Hexalith.EventStore.Admin.Cli/` & `src/Hexalith.EventStore.Admin.Mcp/` -- Handle `501` explicitly in CLI `AdminApiClient` and MCP `ToolHelper`, align `StubCommands` and unregistered `Backup*Command` classes to emit `"Unavailable in this release."` + tracking context on stderr and exit `ExitCodes.Error` (2) -- Closes CLI/MCP honesty gaps under AD-35.
- [x] `docs/` -- Update `api-contracts.md`, `component-inventory.md` (add `DeferredOperationBanner` and update count), `not-implemented.md`, `nuget-packages.md`, and `roadmap.md` -- Keeps docs and inventory guards green.
- [x] `tests/Hexalith.EventStore.Admin.{Abstractions,Server,Server.Host,UI,Cli,Mcp}.Tests/` -- Add closed-matrix/source-scan tests (enforcing atomic promotion) and unit/host/bUnit tests for every matrix row, `401`/`403`/`413`/`400` precedence before `501` with zero downstream calls, legacy deep links, UI read-only/hidden/error/focus behavior, spoofed `Success=true` immunity, CLI exit code `2`, and MCP `501` mapping; update obsolete `200 OK`/`Submit Deferred Request`/`AdminRequestBodySizeTests` in-bounds `import-stream` assertions -- Proves all ACs and I/O matrix rows.

**Acceptance Criteria:**
- R3: WHEN inventory and source-scan tests inspect the catalog, server routes, UI pages/palette, CLI commands, and docs, every deferred capability shall declare route/control, policy, canonical destination, tracking artifact, UI/server disposition, and owning story, and zero fake forms, `"Submit Deferred Request"`, synthetic operation IDs, or uncoordinated status promotions shall pass.
- R5: WHEN unauthenticated, under-privileged, cross-tenant, malformed, or oversized requests hit any retained deferred endpoint, boundary processing shall return `401`/`403`/`400`/`413` ProblemDetails without echoing input, leaking existence/claims, returning `501`, or calling downstream services or audits.
- R6: WHEN an authenticated authorized caller with a valid canonical tenant and bounded inputs calls a retained deferred endpoint, the server shall return typed HTTP `501` with `"Unavailable in this release."`, `reasonCode`, ULID `correlationId`, and tracking context, performing zero EventStore, DAPR, broker, provider, audit, or job mutations.
- R15: WHEN operators navigate to `/backups`, `/compaction`, `/deferred`, disabled `/dapr/health-history`, `/settings`, or legacy restore/import links, hidden controls shall be absent, history and 7.15–7.18 artifacts shall be strictly read-only with exact resource-backed `"Unavailable in this release."` and tracking context, and UI/client/CLI/MCP mappers shall handle all error categories and spoofed `Success=true` without showing accepted, pending, retrying, or completed states.

## Implementation Notes

- Added closed 15-entry `DeferredCapabilityCatalog` and `AdminDeferredOperationProblem` contract under `src/Hexalith.EventStore.Admin.Abstractions/Deferred/` (one type per file).
- Updated `AdminBackupsController`, `AdminStorageController`, and `AdminHealthController` (`!HealthHistoryEnabled`) to enforce auth (`401`), role/canonical tenant scoping (`403`), body size (`413`), and bounded validation (`400`, including `PostConfigure<ApiBehaviorOptions>` `InvalidModelStateResponseFactory` in `AddAdminApi` with ULID `correlationId` and zero echoed input) before returning typed HTTP `501 Not Implemented` with zero downstream service/DAPR/audit calls.
- Updated `src/Hexalith.EventStore.ServiceDefaults/Routing/TechnicalHttpActionObservation.cs` (3 lines) so Story 5.13 technical route-catalog observation accepts actions whose declared response metadata is typed `501 Not Implemented`.
- Consolidated Admin UI ProblemDetails parsing in `AdminProblemResponseParser`, removed deferred forms/buttons/dialogs/file pickers/`"Run Compaction"`/palette items, added `DeferredOperationBanner` and `/deferred` (plus 7 legacy deep-link routes) with resource-backed `"Unavailable in this release."`, gated `EmptyState` on `!_apiUnavailable` in `Backups.razor`/`Compaction.razor`, and aligned CLI/MCP `501` and spoofed-success safety handling.

## Plan Change Log

## Review Triage Log

Quick review pass 1 — 1 high, 3 medium, 1 low, 0 false, 0 maybe-false.

| Finding | Verdict | Route | Evidence and action |
|---|---|---|---|
| Model-binding `400` errors echo raw input and omit ULID `correlationId` | high | patch | `AddAdminApi` omits `ApiBehaviorOptions.InvalidModelStateResponseFactory`, so ASP.NET Core's default `ModelStateInvalidFilter` echoes malformed query/body values (e.g. `?pointInTime=<untrusted>`, `?dryRun=<untrusted>`, `?includeSnapshots=<untrusted>`, `?from=<untrusted>`, blank `import-stream` content) and omits `correlationId`. Register `InvalidModelStateResponseFactory` in `AddAdminApi` to return `AdminDeferredOperationResult.BadRequest(...)` without echoing input, and add host tests asserting no echo + ULID `correlationId`. |
| `DaprHealthHistory.razor` shows `DeferredOperationBanner` on cancellation or `null` payload | medium | patch | Line 119 checks `_isHealthHistoryUnavailable \|\| (_timeline is null && _errorMessage is null)`, so `OperationCanceledException` (which returns early before `finally` clears `_isLoading`) or a `200 OK` `null` payload falsely renders the disabled/unavailable banner. Gate the banner strictly on `_isHealthHistoryUnavailable`, treat `null` as unreadable response (`_errorMessage`), and add bUnit tests for cancellation and `null`. |
| One-type-per-file violation in `AdminProblemResponseParser.cs` | low | patch | New file declares both `AdminProblemResponseParser` and nested `private sealed record ParsedProblem`. Replace `ParsedProblem` with a value tuple so the file declares strictly one C# type. |
| Incomplete cross-surface atomic-promotion governance tests | medium | patch | `DeferredCapabilityInventoryTests` only checks hardcoded substrings, skips `docs/reference/nuget-packages.md`, does not iterate `DeferredCapabilityCatalog.Entries` against server controller reflection (`[Authorize]`/`[ProducesResponseType]`/route) or CLI `BackupCommand.cs` wiring, and `DeferredCapabilityCatalogTests` does not assert non-empty `UiControl`. Strengthen both test classes to cross-check every catalog row against server reflection, `Backups.razor`, `BackupCommand.cs`, and all 5 updated docs. |
| `Backups.razor` and `Compaction.razor` render `EmptyState` alongside load-error `IssueBanner` | medium | patch | When initial load throws (`_apiUnavailable == true`), `_filteredJobs.Count == 0` still renders `<EmptyState>` ("No backups" / "No compaction jobs") alongside the error banner, violating `EXPERIENCE.md` L276. Gate the empty state on `!_apiUnavailable` on both pages and assert its absence in load-error bUnit tests. |

## Design Notes

**Typed `501` ProblemDetails wire shape** (reusing `https://hexalith.io/problems/not-implemented` and `AdminAuthorizationDenial` ULID correlation):
```json
{
  "type": "https://hexalith.io/problems/not-implemented",
  "title": "Not Implemented",
  "status": 501,
  "detail": "Unavailable in this release.",
  "instance": "/api/v1/admin/backups/tenant-a",
  "correlationId": "01J...",
  "reasonCode": "operation-deferred",
  "capabilityId": "backup-create",
  "trackingArtifact": "NFR15",
  "trackingStory": "7.22"
}
```
Disabled `GET /api/v1/admin/health/dapr/history` uses `reasonCode: "health-history-disabled"`.

**Consolidation:** Replace duplicated `HandleErrorStatusAsync` blocks across `AdminBackupApiClient`, `AdminCompactionApiClient`, and `AdminHealthHistoryApiClient` with one internal `AdminProblemResponseParser` matching `AdminStreamApiClient`'s bounded sanitization.

**UI conformance:** `DeferredOperationBanner` renders `FluentMessageBar` (`MessageBarIntent.Info`, `AllowDismiss="false"`) with `@Text["DeferredUnavailableMessage"]` (`"Unavailable in this release."`), tracking ID/story, and link to `/deferred`. `Deferred.razor` groups its two sibling sections in a single `FluentAccordion` with both items expanded by default per `hexalith-ux-instructions.md`.

## Verification

**Commands:**
- `dotnet build Hexalith.EventStore.slnx -c Release -m:1` -- expected: 0 warnings, 0 errors.
- `python3 scripts/verify-admin-endpoint-inventory.py` -- expected: exit 0 (all 68 actions match).
- `dotnet test --project tests/<Project>/<Project>.csproj -c Debug -p:UseHexalithProjectReferences=true` for each of `Hexalith.EventStore.Admin.{Abstractions,Server,Server.Host,UI,Cli,Mcp}.Tests` -- expected: 0 failed (including `AdminUiFluentConformanceTests` and `AdminSurfaceDocumentationTests`).
**Observed post-patch results (local working tree, 2026-12-19):**
- `dotnet build Hexalith.EventStore.slnx -c Release -m:1` — 0 warnings, 0 errors.
- `python3 scripts/verify-admin-endpoint-inventory.py` — exit 0 (68/68 actions agree).
- `Hexalith.EventStore.Admin.Abstractions.Tests` — 531 passed, 0 failed, 0 skipped.
- `Hexalith.EventStore.Admin.Server.Tests` — 894 passed, 0 failed, 13 pre-existing DW2 skips.
- `Hexalith.EventStore.Admin.Server.Host.Tests` — 168 passed, 0 failed, 0 skipped.
- `Hexalith.EventStore.Admin.UI.Tests` — 1,115 passed, 0 failed, 0 skipped (including `AdminUiFluentConformanceTests`, `AdminSurfaceDocumentationTests`, and `DeferredCapabilityInventoryTests`).
- `Hexalith.EventStore.Admin.Cli.Tests` — 385 passed, 0 failed, 0 skipped.
- `Hexalith.EventStore.Admin.Mcp.Tests` — 432 passed, 0 failed, 8 pre-existing DW2 skips.
- `Hexalith.EventStore.ServiceDefaults.Tests` — 205 passed, 0 failed, 0 skipped.
- `git diff --check` — clean.
