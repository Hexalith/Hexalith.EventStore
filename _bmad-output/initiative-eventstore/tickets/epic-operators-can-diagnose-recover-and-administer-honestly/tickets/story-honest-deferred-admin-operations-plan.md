---
title: 'Honest Deferred Admin Operations'
type: feature
ticket: 4
created: '2026-12-19'
status: done
baseline_revision: '99f471f7ea16836b917bbc5c79bf735bc39be6e4'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 1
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

- Added closed 16-entry `DeferredCapabilityCatalog` and `AdminDeferredOperationProblem` contract under `src/Hexalith.EventStore.Admin.Abstractions/Deferred/` (one type per file).
- Updated `AdminBackupsController`, `AdminStorageController`, and `AdminHealthController` (`!HealthHistoryEnabled`) to enforce auth (`401`), role/canonical tenant scoping (`403`), body size (`413`), and bounded validation (`400`, including `PostConfigure<ApiBehaviorOptions>` `InvalidModelStateResponseFactory` in `AddAdminApi` with ULID `correlationId` and zero echoed input) before returning typed HTTP `501 Not Implemented` with zero downstream service/DAPR/audit calls.
- Updated `src/Hexalith.EventStore.ServiceDefaults/Routing/TechnicalHttpActionObservation.cs` (3 lines) so Story 5.13 technical route-catalog observation accepts actions whose declared response metadata is typed `501 Not Implemented`.
- Consolidated Admin UI ProblemDetails parsing in `AdminProblemResponseParser`, removed deferred forms/buttons/dialogs/file pickers/`"Run Compaction"`/palette items, added `DeferredOperationBanner` and `/deferred` (plus 7 legacy deep-link routes) with resource-backed `"Unavailable in this release."`, gated `EmptyState` on `!_apiUnavailable` in `Backups.razor`/`Compaction.razor`, and aligned CLI/MCP `501` and spoofed-success safety handling.

- The resumed build adds a distinct CLI list entry, documents both approved roadmap stories and checks all 16 rows. The palette and Settings enforce the Admin role. Explicit authenticated tenant grants supplement directory results. The literal tenant `all` uses dedicated indexes and receives 503 while they are unavailable. No legacy global index was migrated. Global DAPR history requires the explicit platform read scope and permission.
- The [deferred work companion](../../../deferred-work-7-4.md) records resolution of the original three follow-ups and the unrelated packaging test concern. The main deferred-work file links to this companion.

## Plan Change Log

2026-12-19, review iteration 1. The original tasks left scope enforcement, role-based disclosure and terminal response handling underspecified. Follow the pass 2 triage below to avoid exposing global history, misleading outcomes or unsupported tracking. KEEP the existing tracked and untracked remediation work, typed 501 contract, validated 400/403/413 precedence, implemented export and snapshot behavior, review regression tests and original baseline. The starting checkout contains user edits. No implementation edits from this run to revert.

**Implementation tasks** (pass 2, including patch rows)
- [x] Admin.Server, Contracts/Routing/AdminPlatformScopeCatalog.cs and Admin.UI/Services/AdminHealthHistoryApiClient.cs — DAPR history is global. Apply explicit platform read scope and permission as for GetSystemHealth, reject tenant selectors, update metadata/docs and HTTP tests. Preserve enabled reads. In DaprBackupQueryService.cs and DaprStorageQueryService.cs prevent foreign records escaping a scoped read. Test mixed data including literal tenant all.
- [x] Admin.UI/Pages/{Backups,Compaction,Deferred}.razor — explicit canonical directory selection, no implicit or repaired scope, validate history rows before display, handle native export dismissal, role-filter the catalog and legacy pages. Cover with bUnit.
- [x] Admin.UI/Services and Pages/DaprHealthHistory.razor — fix all pass 2 response, timeout, logging and disabled contract findings and add focused tests. Admin.Cli/Client/AdminApiClient.cs and Admin.Mcp/Tools/BackupWriteTools.cs — correct CLI error mapping and MCP metadata with tests.
- [x] docs/community/roadmap.md — document approved follow-up stories BACKLOG-COMPACTION and BACKLOG-STREAMING-EXPORT with scope, dependencies and acceptance, no runtime authority. Bind catalog IDs, destinations, dispositions and routes independently in docs and DeferredCapabilityInventoryTests.cs. Verify the prior review checklist against current changes.
- Verification jobs must use run-with-temp with repository copies, feeds and build outputs under its TMPDIR. Preserve existing changes and leave unrelated packaging work untouched. Wait for child work. No Git mutations.

## Review Triage Log

Quick review pass 1 — 1 high, 3 medium, 1 low, 0 false, 0 maybe-false.

| Finding | Verdict | Route | Evidence and action |
|---|---|---|---|
| Model-binding `400` errors echo raw input and omit ULID `correlationId` | high | patch | `AddAdminApi` omits `ApiBehaviorOptions.InvalidModelStateResponseFactory`, so ASP.NET Core's default `ModelStateInvalidFilter` echoes malformed query/body values (e.g. `?pointInTime=<untrusted>`, `?dryRun=<untrusted>`, `?includeSnapshots=<untrusted>`, `?from=<untrusted>`, blank `import-stream` content) and omits `correlationId`. Register `InvalidModelStateResponseFactory` in `AddAdminApi` to return `AdminDeferredOperationResult.BadRequest(...)` without echoing input, and add host tests asserting no echo + ULID `correlationId`. |
| `DaprHealthHistory.razor` shows `DeferredOperationBanner` on cancellation or `null` payload | medium | patch | Line 119 checks `_isHealthHistoryUnavailable \|\| (_timeline is null && _errorMessage is null)`, so `OperationCanceledException` (which returns early before `finally` clears `_isLoading`) or a `200 OK` `null` payload falsely renders the disabled/unavailable banner. Gate the banner strictly on `_isHealthHistoryUnavailable`, treat `null` as unreadable response (`_errorMessage`), and add bUnit tests for cancellation and `null`. |
| One-type-per-file violation in `AdminProblemResponseParser.cs` | low | patch | New file declares both `AdminProblemResponseParser` and nested `private sealed record ParsedProblem`. Replace `ParsedProblem` with a value tuple so the file declares strictly one C# type. |
| Incomplete cross-surface atomic-promotion governance tests | medium | patch | `DeferredCapabilityInventoryTests` only checks hardcoded substrings, skips `docs/reference/nuget-packages.md`, does not iterate `DeferredCapabilityCatalog.Entries` against server controller reflection (`[Authorize]`/`[ProducesResponseType]`/route) or CLI `BackupCommand.cs` wiring, and `DeferredCapabilityCatalogTests` does not assert non-empty `UiControl`. Strengthen both test classes to cross-check every catalog row against server reflection, `Backups.razor`, `BackupCommand.cs`, and all 5 updated docs. |
| `Backups.razor` and `Compaction.razor` render `EmptyState` alongside load-error `IssueBanner` | medium | patch | When initial load throws (`_apiUnavailable == true`), `_filteredJobs.Count == 0` still renders `<EmptyState>` ("No backups" / "No compaction jobs") alongside the error banner, violating `EXPERIENCE.md` L276. Gate the empty state on `!_apiUnavailable` on both pages and assert its absence in load-error bUnit tests. |

Quick review pass 2, resumed against the remediation branch.

| Finding | Verdict | Route | Evidence and action |
|---|---|---|---|
| Health history scope | high | bad_plan | AdminHealthController.GetComponentHealthHistoryAsync has only role checks. Its platform-wide data has no tenant key. Add the same explicit platform admission as GetSystemHealth. |
| Implicit tenant selection | high | bad_plan | Both job pages default to option zero, trim URL inputs and insert arbitrary values as options, contrary to AD-27. Require explicit validated selection. |
| History record isolation | high | bad_plan | Both Dapr query services return the full index even for the tenant named all, which shares the legacy global suffix. The new pages accept the entire result. Check scope at both boundaries. |
| Role disclosure | medium | bad_plan | Deferred.razor gives every role all operational links including AdminFull Settings. Gate the grids and aliases by authenticated role. |
| Missing future owners | medium | patch | The catalog's two BACKLOG identifiers have no matching document. The user approved both as roadmap stories on 2026-12-19. |
| Destination equivalence | medium | bad_plan | DeferredCapabilityInventoryTests derives both expected and actual pages from the same destination key. An independent documented mapping must pin each capability. |
| Unbounded success reads | medium | bad_plan | ResponseHeadersRead ends the client deadline before JSON consumption in all three clients. IOException can also escape the pages. Bound body reads and map failures. |
| Untrusted problem text | medium | bad_plan | The parser forwards arbitrary 4xx detail and health displays raw exception messages. Use local safe outcomes. |
| Inconsistent disabled contract | medium | bad_plan | Health checks only HTTP status and reason. Missing type is synthesized and mismatched capability passes. Require consistent data. |
| URL logging | medium | patch | AdminBackupApiClient includes the description query in logged URLs. Log only the catalog operation. |
| CLI tracking spoof | medium | bad_plan | BuildProblemMessage uses upstream tracking before a command can check the catalog. Resolve locally. |
| CLI malformed fields | medium | patch | TryGetInt32 on a string and GetString on malformed escapes can throw InvalidOperationException outside the JSON catch. Return the safe failure. |
| MCP confirmation metadata | medium | patch | BackupWriteTools descriptions promise preview and execution despite the guard. Correct both descriptions. |
| Export dialog dismissal | medium | bad_plan | The explicit Cancel button invalidates the export generation but FluentDialog dismissal leaves the dialog marked open. Handle both paths. |
| Packaging property evaluation | medium | defer | Three audit overrides came from the unrelated container publishing change c958f69174833d9ca02f5e7e143e68e95c78e683, before Admin remediation. No change to those tests here. |

Quick review pass 3, after remediation. All seven findings were patched and tested. No new runtime operations were added.

| Finding | Verdict | Route | Evidence and action |
|---|---|---|---|
| Settings and palette visibility | medium | patch | RouteView has no role check. Settings and Export Stream bypass the navigation restrictions. Apply the existing admin role check to the page and palette filter. |
| Incomplete tenant directory | high | patch | ListTenants requires Admin and recent streams require admin:read. Authorized tenant-bound operators may have neither. Include validated explicit grants in the available choices without auto-selecting one. |
| Scalar query ambiguity | medium | patch | MVC can bind a blank nullable date as null or only the first supplied value. Apply the existing raw optional query guard to all boolean and date parameters. |
| Incomplete history records | medium | patch | The default JSON options permit absent constructor parameters, including status and the ID used by TruncateId. Enforce required fields before presenting records. |
| Untrusted history messages | medium | patch | The job details, export failure toast and health status copy still use returned text. Use safe local strings. |
| Literal all key | high | patch | Filtering the shared legacy suffix cannot distinguish an incomplete tenant index from a global result. Use a distinct key for the literal tenant and withhold ambiguous data per AD-27. |
| Inventory policy and artifact | medium | patch | The independent mapping omits policy and artifact. Palette label checks miss renamed legacy links. Pin both fields and check destinations. |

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

### 2026-12-20 acceptance

- Maintainer `jpiquot` merged [PR #466](https://github.com/Hexalith/Hexalith.EventStore/pull/466) into `main` at `2026-12-20T08:50:33Z`. The merged revision `45172c2d4994a23ba47334ac3bc0c05d986b5e1b` and tested PR head `18f009e70ea77f9dd84b2439f72798fb3bb6944c` have identical Git trees.
- [PR build and tests](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50601937143/job/156138680564) passed on that PR head, including the Release build, unit tests and integration tests.
- `python3 references/Hexalith.Builds/check.py` passed on the same head with 22,197 tests passed, zero failed and 60 skipped across 21 projects. The initial 137 ms result for `RehydrateAsync_ThousandEvents_CompletesWithin100ms` did not recur in the full run with six .NET processors. The 100 ms limit was unchanged.

### 2026-12-19 remediation

Verified in a disposable copy of the working tree based on `4d1c0bcf0a9bb33367c0440ab2cddffa8ee651d4`.

- `dotnet build Hexalith.EventStore.slnx -c Release -m:1` passed with zero warnings and errors.
- `python3 scripts/verify-admin-endpoint-inventory.py` matched all 68 actions.
- `git diff --check` passed.
- Ran `dotnet test --project "tests/$project/$project.csproj" -c Debug -p:UseHexalithProjectReferences=true` individually for each project below. The 21 DW2 skips were pre-existing. No story test was skipped.

| Project | Passed | Failed | Skipped |
|---|---:|---:|---:|
| Hexalith.EventStore.Admin.Abstractions.Tests | 531 | 0 | 0 |
| Hexalith.EventStore.Admin.Server.Tests | 917 | 0 | 13 |
| Hexalith.EventStore.Admin.Server.Host.Tests | 169 | 0 | 0 |
| Hexalith.EventStore.Admin.UI.Tests | 1190 | 0 | 0 |
| Hexalith.EventStore.Admin.Cli.Tests | 387 | 0 | 0 |
| Hexalith.EventStore.Admin.Mcp.Tests | 427 | 0 | 8 |
| Hexalith.EventStore.ServiceDefaults.Tests | 210 | 0 | 0 |
| **Total** | **3831** | **0** | **21** |

The matrix is covered by AdminDeferredOperationsHostTests and AdminRequestBodySizeTests (typed 501, scope denial and bounded validation), DeferredCapabilityInventoryTests, DeferredPageTests, BackupsPageTests and CompactionPageTests (16 entries, seven aliases, read-only tracking and scoped history), and the client, resilience, CLI and MCP tests (terminal failures and spoofed success). No separate scheduler or mutation-audit service is registered for these operations. The host checks observe the command services, DAPR state and HTTP provider boundaries.

### Original implementation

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

## Code Review

The following report describes the original review. Its 26 patches and three previously deferred history/export issues were addressed in the remediation above. The original findings and evidence are retained for context.

### 2026-12-19

**Code review complete.** 0 `decision-needed`, 26 `patch`, 3 `defer`, 4 rejected.

**Hold acceptance of Story 7.4.** All four reviewers completed the review of `34fa117d8` against its direct parent. The same patch is present on the local `origin/main` at `007f17c65`. The three highest-impact findings concern tenant selection for validation and restore, mandatory tenant selection for history reads, and retries that hide an HTTP 501. The history issue predates this patch and still affects acceptance.

#### Patches

The reviewer’s three recommendations were approved on 2026-12-19. The following three items record those decisions.

- [x] [Review][Patch] Validation and restore disclose availability without a selected scope (high) [src/Hexalith.EventStore.Admin.Server/Controllers/AdminBackupsController.cs:103] [src/Hexalith.EventStore.Admin.Server/Controllers/AdminBackupsController.cs:131]
  Require an explicit canonical tenant for validation and restore, and update the callers and inventory. Both backup-ID actions check the global Admin role and ID syntax alone. I reproduced 501 with tenantId=system on both. Existing metadata calls these tenantless, but the story requires explicit scope before disclosure. No backup was accessed.
- [x] [Review][Patch] Diagnostic IDs pass as ULIDs (medium) [src/Hexalith.EventStore.Admin.Server/Authorization/AdminAuthorizationDenial.cs:29]
  Enforce ULIDs for the deferred response and its matching header while retaining inbound diagnostic IDs separately. The diagnostic grammar accepts request-123 and the middleware restores it on response start. The Kestrel test even expects a GUID header. Consumers cannot assume the story’s ULID format.
- [x] [Review][Patch] Tracking owner identifies current story (medium) [src/Hexalith.EventStore.Admin.Abstractions/Deferred/DeferredCapabilityCatalog.cs:143]
  Assign approved implementation stories for compaction and streaming export. No dedicated implementation stories were found in the initiative ticket inventory. Establish the owning stories before referencing their IDs. The catalog assigns compaction and streaming export to 7.4, which supplies neither engine. The tracking column fails to identify the required future owner.

The remaining findings cover the implementation and its tests.

- [x] [Review][Patch] The named client retries a terminal 501 (high) [src/Hexalith.EventStore.Admin.UI/Services/AdminHealthHistoryApiClient.cs:33]
  The configured retry handler consumed 501 and returned a subsequent 200 in a two-call check. This hides disabled health history from the page and can repeat deferred submissions. Treat 501 as terminal for the named AdminApi client and test the registered pipeline with a 501 followed by 200.
- [x] [Review][Patch] Model binding erases invalid whitespace before validation (medium) [src/Hexalith.EventStore.Admin.Server/Controllers/AdminDeferredOperationResult.cs:117] [src/Hexalith.EventStore.Admin.Server/Controllers/AdminBackupsController.cs:87]
  The test host returned 501 for a 257-space description and a blank compaction domain. Invalid inputs should return 400 before disclosure. Validate supplied query values before MVC converts whitespace to null. Cover the server boundary with whitespace and omitted values.
- [x] [Review][Patch] Safe model-binding responses apply to the entire host (medium) [src/Hexalith.EventStore.Admin.Server/Configuration/ServiceCollectionExtensions.cs:83]
  The post-configuration replaces the host factory even on implemented actions. Existing consumers lose field-level validation results and hosts lose customized formatting. Preserve the previous validation factory outside the affected actions and test a co-hosted controller.
- [x] [Review][Patch] Any typed 501 substitutes for success metadata (medium) [src/Hexalith.EventStore.ServiceDefaults/Routing/TechnicalHttpActionObservation.cs:152]
  An unrelated action can drop all success metadata and pass this check with a 501 string. The exception lacks limits for action identity and response type. Limit the exception to designated deferred actions with typed ProblemDetails. Keep the existing success requirement elsewhere.
- [x] [Review][Patch] Response size is checked after HttpClient buffers the body (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminProblemResponseParser.cs:156] [src/Hexalith.EventStore.Admin.UI/Services/AdminProblemResponseParser.cs:152]
  All three clients use default response buffering. The 64 KiB parser limit does not bound the network read or initial allocation. Request response headers first and enforce the error-body cap while reading. Keep a bound on the time allowed to read content.
- [x] [Review][Patch] Unexpected 202 treated as a completed read (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminProblemResponseParser.cs:53]
  IsSuccessStatusCode already includes 202. A parseable non-final response is presented as history despite allowAccepted being false. Specify the final response codes allowed per method and test 202 on history reads.
- [x] [Review][Patch] The health page infers disabled collection from conflicting status or type (medium) [src/Hexalith.EventStore.Admin.UI/Services/Exceptions/AdminApiProblemException.cs:46] [src/Hexalith.EventStore.Admin.UI/Pages/DaprHealthHistory.razor:420]
  A 404 bearing the deferred type URI and an unrelated 501 both reach the disabled banner. Existing tests only exercise consistent payloads. Require a consistent HTTP status and disabled-history contract. Give conflicting or unrecognized responses a safe generic error.
- [x] [Review][Patch] Upstream copy and tracking can contradict the catalog (medium) [src/Hexalith.EventStore.Admin.UI/Pages/DaprHealthHistory.razor:122] [src/Hexalith.EventStore.Admin.UI/Services/AdminProblemResponseParser.cs:78]
  The parser accepts arbitrary 501 detail and the UI prefers upstream tracking fields. A success phrase or unrelated story can reach the displayed error or banner. Use local unavailable copy and approved catalog tracking. Test contradictory upstream detail, capability and tracking values.
- [x] [Review][Patch] Malformed string escapes can escape the parser (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminProblemResponseParser.cs:171]
  An isolated .NET check confirmed that JsonElement.GetString throws InvalidOperationException for an unpaired surrogate. It escapes the parser and the two job pages’ catches. Handle malformed field values at the JSON boundary and test an unpaired escaped surrogate.
- [x] [Review][Patch] Overlapping history loads publish mixed results (medium) [src/Hexalith.EventStore.Admin.UI/Pages/DaprHealthHistory.razor:375]
  Range controls remain enabled while requests are outstanding. A 501 followed by an overlapping 200 leaves both the disabled banner and timeline visible. Publish only the latest health request’s result and clear incompatible state together.
- [x] [Review][Patch] MCP still offers confirmation (medium) [src/Hexalith.EventStore.Admin.Mcp/Tools/BackupWriteTools.cs:42]
  The registered backup-trigger tool offers confirm=true before reaching the catalog check. Only the confirmed path reports unavailable. Resolve availability before offering confirmation and test the default preview as well as confirmed calls.
- [x] [Review][Patch] Resilience exceptions escape UI handling (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminBackupApiClient.cs:39]
  The configured standard handler can raise TimeoutRejectedException or BrokenCircuitException. Neither is caught by the new client filters or the history pages, allowing a failed render. Map Polly timeout and circuit-open failures to the existing safe states without swallowing caller cancellation.
- [x] [Review][Patch] The inventory test does not bind catalog routes and destinations to actual endpoints (medium) [tests/Hexalith.EventStore.Admin.UI.Tests/Governance/DeferredCapabilityInventoryTests.cs:143] [tests/Hexalith.EventStore.Admin.UI.Tests/Governance/DeferredCapabilityInventoryTests.cs:156]
  The source scan checks symbols and selected phrases. Swapping the restore template for validation or changing its destination to /settings passes the independent checks. Check installed verbs and route templates against each catalog row, including expected destinations and corresponding documentation.
- [x] [Review][Patch] Export submission and focus coverage was deleted (medium) [tests/Hexalith.EventStore.Admin.UI.Tests/Pages/BackupsPageTests.cs:132]
  The remaining test clicks Cancel and checks the dialog disappeared. It never submits, checks the download or error, or verifies restored focus. Restore download and failure tests and verify focus on the initiating control after the dialog closes.
- [x] [Review][Patch] Legacy deep-link tests bypass router dispatch (medium) [tests/Hexalith.EventStore.Admin.UI.Tests/Pages/DeferredPageTests.cs:51]
  The tests set a mock location then construct Deferred directly. Competing registrations or broken dispatch would be missed. Navigate through the real router for all seven aliases and check the read-only result.
- [x] [Review][Patch] Disabled history component validation lacks HTTP coverage (medium) [src/Hexalith.EventStore.Admin.Server/Controllers/AdminHealthController.cs:111]
  The HTTP tests exercise invalid dates but omit invalid and overlength component filters, leaving validation precedence unprotected. Test an invalid character and a 129-character component with history disabled. Require a safe 400 and no service work.
- [x] [Review][Patch] Planning rows do not state dependencies or risks (medium) [src/Hexalith.EventStore.Admin.Abstractions/Deferred/DeferredCapabilityCatalog.cs:236]
  All four rows restate the name and planning status only. The read-only grid has no additional dependency or risk source. Null policy is appropriate for artifacts without runtime operations. Include approved dependency or risk details for all four planning artifacts while keeping them read-only.
- [x] [Review][Patch] List stub borrows the creation entry (medium) [src/Hexalith.EventStore.Admin.Cli/Commands/Backup/BackupCommand.cs:21]
  The registered list stub uses createCapability. The matrix cannot independently describe the unavailable CLI read and the implemented server read. Track the CLI list stub independently from creation and the implemented server read.
- [x] [Review][Patch] Failed history loads still render zero or stale metrics (medium) [src/Hexalith.EventStore.Admin.UI/Pages/Compaction.razor:98] [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:82]
  The previous fix hides EmptyState only. A failed initial load still reports zero or Never, and previous rows and counters remain visible after failure without a stale label. Hide unavailable metrics and label or clear stale results after failure. Test initial failures and refresh failures.
- [x] [Review][Patch] Zero-call tests only check service substitutes (medium) [tests/Hexalith.EventStore.Admin.Server.Tests/IntegrationTests/AdminDeferredOperationsHostTests.cs:339]
  Tests check command and query substitutes but do not protect separate audit admission, job scheduling or provider calls. No such calls were found in the reviewed actions. Observe audit admission and other downstream boundaries in the host fixture in addition to the service substitutes.
- [x] [Review][Patch] Export summary misstates availability (low) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:47]
  The shared banner directs read-only users to a hidden button and points admins in the wrong direction. Remove the directional claim and make the export hint role-aware.
- [x] [Review][Patch] CLI tests lose original stderr writer (low) [tests/Hexalith.EventStore.Admin.Cli.Tests/Commands/Backup/BackupTriggerCommandTests.cs:61]
  Replacing rather than restoring Console.Error breaks an outer runner’s output capture. Restore the captured Console.Error writer in finally.
- [x] [Review][Patch] Invalid canonical ULID example (low) [docs/reference/problems/not-implemented.md:62]
  The example and client fixture contain U, which MessageIdGrammar v2 excludes. Use a v2-valid ULID in the documentation and client fixtures.

#### Pre-existing issues

- [x] [Review][Defer] History reads omit the required tenant (high) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:311] [src/Hexalith.EventStore.Admin.UI/Pages/Compaction.razor:205] [tests/Hexalith.EventStore.Admin.UI.Tests/Pages/BackupsPageTests.cs:196] — Deferred. The unscoped reads predate this commit. Resolve in a focused follow-up before accepting retained history. Both loaders send null, even after selecting a tenant. HTTP tests returned 403 unscoped and 200 with tenantId=tenant-a on both routes. The substitute-based tests hide this pre-existing break in the retained feature.
- [x] [Review][Defer] Cancelled export can still download (medium) [src/Hexalith.EventStore.Admin.UI/Pages/Backups.razor:516] — Deferred. The existing export workflow lacked in-flight cancellation. Follow up separately on the implemented operation. Cancel stays enabled. Dismissal leaves the operation token live and a late success can download and close a subsequently opened dialog.
- [x] [Review][Defer] Null history becomes false empty history (medium) [src/Hexalith.EventStore.Admin.UI/Services/AdminBackupApiClient.cs:37] — Deferred. The prior job clients already mapped null to empty. Address with the retained history fix. Both clients coalesce null to an empty list. A malformed response can falsely report no historical records.

#### Acceptance criteria

| Story scenario | Result | Evidence |
| --- | --- | --- |
| Closed capability inventory | Partial | 15 rows are present. CLI list tracking and future ownership are incomplete. |
| Hidden controls and direct links | Partial | Deferred form and palette actions are gone. Seven aliases are declared and the component renders the notice. Router dispatch is untested. |
| Read-only history and tracking | Fails | Both page requests omit the required tenant. Empty and stale summaries can mislead after a failed read. |
| Authorized direct calls | Partial | Five deferred writes and disabled history return typed 501 in host tests. The compatibility host preserves non-ULID diagnostic IDs. No downstream mutation was found. |
| Denial and bounded validation | Fails | The role, ordinary malformed input, and import size tests pass. Reserved tenant selectors on validate and restore, a blank domain and a 257-space description still reached 501. |
| Safe client and UI outcomes | Fails | Spoofed write success is guarded. The configured client retried 501, inconsistent responses can override the catalog, and the MCP preview still invites submission. |
| Planning-only artifacts | Partial | All four artifacts render without runnable controls. Dependencies and risks are missing. |
| Atomic promotion | Partial | The checks cover selected source and documentation strings. Catalog routes and destinations can drift independently. |
| Completion evidence | Partial | Release build and all seven focused test projects passed. The history integration, router, export and side-effect assertions have gaps. |

#### Previous review fixes

| Previous finding | Verification |
| --- | --- |
| Model-binding errors echo input | The tested 400 responses avoid echoing sentinels. The factory applies host-wide and correlation remains dependent on the inbound header. |
| Health cancellation and JSON null | Fixed for the tested cases. Cancellation does not show the disabled banner and null produces a read error. |
| Parser declares two types | Fixed. The parsed result uses a tuple. |
| Cross-surface inventory | Partially fixed. UI control, CLI wiring and all five documents are checked. Verb, route and destination equivalence remain unverified. |
| Empty state alongside errors | Fixed for the empty-state component on both pages. Summary cards still show zero, Never or stale counts. |

#### Independent verification

- `git diff --check 34fa117d8^ 34fa117d8` passed. `python3 scripts/verify-admin-endpoint-inventory.py` matched all 68 actions.
- In an isolated copy of the commit, `dotnet test --project tests/<Project>/<Project>.csproj -c Debug -p:UseHexalithProjectReferences=true` passed for Admin.Abstractions, Admin.Server, Admin.Server.Host, Admin.UI, Admin.Cli, Admin.Mcp and ServiceDefaults. Totals were 3,730 passed, 21 skipped and zero failed. Server accounted for 13 skips and MCP for eight.
- The [GitHub CI job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50534785759/job/155929104403) reported success for the restore and Release build step. This is separate from the overall CI result.
- Disposable HTTP checks compared unscoped and tenant-scoped history reads and exercised validation. A separate check used the registered AdminApi pipeline with a test catalog entry for health history and simulated 501 then 200. It recorded two calls and no deferred exception. These checks did not change the tracked tests.

#### Rejected

- `false` — Legacy navigation uses generic tracking. The banner labels the legacy-route notice itself. The actual capabilities and their distinct story identifiers are visible directly below.
- `false` — Bounded export still interactive on /backups. The approved plan explicitly preserves the implemented bounded export on /backups.
- `false` — Controllers only mapped in compatibility host. The activity-only profile deliberately excludes admin MVC. Scope is retained endpoints in Compatibility.
- `false` — CLI paths tested outside registration. RegisteredSubcommand_IsExplicitlyUnavailableAndReturnsError covers all three real subcommands. The legacy success branch is unreachable while deferred and the plan asks to keep it guarded.
