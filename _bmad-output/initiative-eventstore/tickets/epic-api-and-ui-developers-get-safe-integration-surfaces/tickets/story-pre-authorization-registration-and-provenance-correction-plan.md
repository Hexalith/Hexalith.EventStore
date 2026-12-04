---
baseline_commit: 25def99ef1f62a3fe049b02201d16836a835dc4a
ticket: 7
status: done
type: feature
v6_key: 2-7-pre-authorization-registration-and-provenance-correction
---

# Story 2.7: Outbound DAPR Routing-Header Ownership

Status: done

<!-- Note: Validation is optional. Run validate-create-story for quality check before dev-story. -->

## Story

As a platform maintainer,
I want outbound DAPR service-invocation clients to own and replace the sidecar routing headers through a single platform handler,
so that a caller- or inbound-supplied `dapr-app-id` / `dapr-api-token` can never duplicate or hijack sidecar routing or leak a token, and no host re-implements the handler.

## Acceptance Criteria

1. **Replace semantics (the policy).** A platform-owned outbound DAPR service-invocation handler in `Hexalith.EventStore.Client`, when it processes an outbound request, **removes** any pre-existing `dapr-app-id` then sets the configured app id as the **single** value; **removes** any pre-existing `dapr-api-token` unconditionally, then sets the configured token **only when one is present** (else the request carries no token header). It never uses a bare `TryAddWithoutValidation` (append) for these headers.
2. **Innermost in the chain.** The handler runs **last** (innermost, closest to the network) in each host's client handler chain — after any inbound bearer / header-forwarding handler — so it has the final say over the control-plane headers.
3. **Centralized + reusable across both wiring shapes.** The handler is wired through a single platform extension usable by **both** client shapes in use:
   - the typed gateway client `AddEventStoreGatewayClient(...)` (Sample.Api, Sample.BlazorUI), and
   - a plain named `AddHttpClient(...)` builder (Admin.UI's `"AdminApi"` client, app id `eventstore-admin`).
   Sample.Api, Sample.BlazorUI, and Admin.UI wire only the platform extension; their three local `DaprAppIdHandler` copies are **deleted**.
4. **Regression proof (seeded pre-existing header).** A unit test seeds a conflicting `dapr-app-id` **and** `dapr-api-token` on the outbound request, runs the handler, and asserts the captured outgoing request carries **exactly one** authoritative value for each (the injected value discarded). A second case: with **no** token configured but a pre-existing `dapr-api-token` seeded, the outgoing request carries **no** token header. Happy-path single-value behavior remains asserted.
5. **Guardrail (regression lock).** A structural test fails if any host declares its own DAPR routing-header `DelegatingHandler` or uses `TryAddWithoutValidation` for `dapr-app-id` / `dapr-api-token`. It passes only when the sole setter of these headers is the platform handler.
6. **Tenants submodule = coordinated follow-up.** The identical `references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/DaprAppIdHandler.cs` is **not** modified in this story. The required equivalent fix is recorded as a coordinated submodule follow-up requiring maintainer approval (Story 2.4 lineage).
7. **Green gates.** Release build is clean and all configured focused tests pass — including the new replacement and guardrail tests — with no CA2007 / warnings-as-errors regressions.

## Tasks / Subtasks

- [x] **Task 1 — Canonical platform handler** (AC: 1, 2)
  - [x] Add `src/Hexalith.EventStore.Client/Handlers/DaprServiceInvocationHandler.cs` — `internal sealed class DaprServiceInvocationHandler(string appId, string? apiToken) : DelegatingHandler`. In `SendAsync`: `ArgumentNullException.ThrowIfNull(request)`; `Headers.Remove("dapr-app-id")` then `TryAddWithoutValidation("dapr-app-id", appId)`; `Headers.Remove("dapr-api-token")` then, only when `apiToken is { Length: > 0 }`, `TryAddWithoutValidation("dapr-api-token", apiToken)`.
  - [x] Keep it `internal` — publicly exposed only via the extension in Task 2 (minimizes the published Client package's public surface). Match the existing `Hexalith.EventStore.Client` file style (see `Registration/EventStoreServiceCollectionExtensions.cs`).
- [x] **Task 2 — Reusable wiring extension** (AC: 3)
  - [x] Add `AddEventStoreDaprServiceInvocation` in `Client/Registration/EventStoreServiceCollectionExtensions.cs`, with an optional `apiToken` argument, that appends the handler via `builder.AddHttpMessageHandler(() => new DaprServiceInvocationHandler(appId, apiToken))`. Ensure it appends **last** so it stays innermost (call it after the auth/forwarding handler registration — document the ordering requirement in XML docs, referencing AD-18).
  - [x] Validate args (`ThrowIfNullOrWhiteSpace(appId)`).
- [x] **Task 3 — Migrate the three in-repo hosts** (AC: 3)
  - [x] `samples/Hexalith.EventStore.Sample.Api/Program.cs:76` → replace `.AddHttpMessageHandler(() => new DaprAppIdHandler("eventstore", daprApiToken))` with `.AddEventStoreDaprServiceInvocation("eventstore", daprApiToken)`. Delete `samples/Hexalith.EventStore.Sample.Api/Services/DaprAppIdHandler.cs`.
  - [x] `samples/Hexalith.EventStore.Sample.BlazorUI/Program.cs:64` → same replacement (`"eventstore"`). Delete `samples/Hexalith.EventStore.Sample.BlazorUI/Services/DaprAppIdHandler.cs`.
  - [x] `src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs:115` → replace `.AddHttpMessageHandler(() => new DaprAppIdHandler("eventstore-admin", daprApiToken))` with `.AddEventStoreDaprServiceInvocation("eventstore-admin", daprApiToken)` on the `"AdminApi"` `IHttpClientBuilder`. Delete `src/Hexalith.EventStore.Admin.UI/Services/DaprAppIdHandler.cs`.
  - [x] Grep for any remaining `DaprAppIdHandler` references in this repo (usings, tests) and update them.
- [x] **Task 4 — Replacement unit tests** (AC: 1, 4)
  - [x] Add tests in `tests/Hexalith.EventStore.Client.Tests` (Tier 1) using a capturing `HttpMessageHandler` (mirror the `CaptureHandler` pattern in `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGatewayHandlerTests.cs`): (a) seed conflicting `dapr-app-id`+`dapr-api-token` → assert `GetValues(...).ShouldBe(["eventstore"])` / `["secret-token"]` (single authoritative value); (b) no token configured + seeded token → `request.Headers.Contains("dapr-api-token").ShouldBeFalse()`; (c) clean request happy path unchanged.
  - [x] Update `SampleApiGatewayHandlerTests` so it exercises the platform extension (not a deleted local handler); keep its 202/ETag/304 assertions intact.
- [x] **Task 5 — Guardrail structural test** (AC: 5)
  - [x] Add a structural/guardrail test (extend `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiStructuralTests.cs` and/or add one in `Client.Tests` / `Admin.UI.Tests`) that fails if a host assembly declares a `DelegatingHandler` type setting `dapr-app-id`, or if host source under `**/Services/` contains `DaprAppIdHandler` or `TryAddWithoutValidation("dapr-app-id"` / `"dapr-api-token"`. Prefer a source-scan for the `TryAddWithoutValidation` clause (reflection can't see the call); assembly-reflection for the "no host-local handler type" clause. Emit a support-safe failure message naming the offending host + the AD-18 rule.
  - [x] Confirm `SampleApiStructuralTests` does not still assert the *existence* of the now-deleted local handler; update those assertions to point at the platform handler.
- [x] **Task 6 — Tenants follow-up + gates** (AC: 6, 7)
  - [x] Do **not** edit the Tenants submodule. Confirm the coordinated follow-up is recorded (deferred-work.md already annotated; leave a `File List` note).
  - [x] Run: `dotnet build Hexalith.EventStore.slnx -c Release`; `dotnet test tests/Hexalith.EventStore.Client.Tests/`; `dotnet test tests/Hexalith.EventStore.Sample.Tests/`; `dotnet test tests/Hexalith.EventStore.Admin.UI.Tests/`. All green, no CA2007 regressions.

## Dev Notes

### What this is (and is not)
- **Governed by architecture invariant AD-18** — *Outbound Sidecar Control-Plane Headers Are Handler-Owned* (`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`). The story implements AD-18 verbatim. Full rationale + decision record: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-07-outbound-dapr-routing-header-policy.md`.
- **Honest severity (do not overstate — Epic 1 retro R1-A8 false-CRITICAL rule):** in the three hosts today the outbound `HttpRequestMessage` is freshly created per call and the inbound-forwarding handlers forward only `Authorization`, so there is no *known live* exploit path that seeds a conflicting `dapr-app-id`. This is a **defense-in-depth + invariant guarantee**: the handler must own the control-plane headers regardless of what any current or future forwarding handler does. Frame commit messages and notes accordingly (`fix:`/`refactor:`, not a security-CRITICAL claim).

### Root defect (pre-existing pattern)
Four byte-identical `DaprAppIdHandler` copies each do `request.Headers.TryAddWithoutValidation("dapr-app-id", appId)` — **append**, not replace. `HttpHeaders.TryAddWithoutValidation` adds an additional value when one already exists; DAPR's resolution of a duplicated `dapr-app-id` is undefined. The fix is `Remove` + `TryAddWithoutValidation`.

### Files being changed
| File | Change | Current state / notes |
| --- | --- | --- |
| `src/Hexalith.EventStore.Client/Handlers/DaprServiceInvocationHandler.cs` | **NEW** | Canonical `internal sealed` handler, replace semantics. |
| `src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs` | **UPDATE** | Already holds `AddEventStoreGatewayClient` + K&R brace style. Add `AddEventStoreDaprServiceInvocation(IHttpClientBuilder, appId, apiToken?)`. |
| `samples/Hexalith.EventStore.Sample.Api/Program.cs` | **UPDATE** | Line ~76 wires local handler after `InboundBearerForwardingHandler`. |
| `samples/Hexalith.EventStore.Sample.Api/Services/DaprAppIdHandler.cs` | **DELETE** | app id `eventstore`. |
| `samples/Hexalith.EventStore.Sample.BlazorUI/Program.cs` | **UPDATE** | Line ~64 wires local handler after `EventStoreApiAuthorizationHandler`. |
| `samples/Hexalith.EventStore.Sample.BlazorUI/Services/DaprAppIdHandler.cs` | **DELETE** | app id `eventstore`. |
| `src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs` | **UPDATE** | Line ~110-115: **plain `AddHttpClient("AdminApi", …)`**, NOT `AddEventStoreGatewayClient`; app id `eventstore-admin`. This is why the extension must target `IHttpClientBuilder`, not be baked into the gateway-client method. |
| `src/Hexalith.EventStore.Admin.UI/Services/DaprAppIdHandler.cs` | **DELETE** | app id `eventstore-admin`. |
| `tests/Hexalith.EventStore.Client.Tests/*` | **NEW** | Replacement unit tests (Tier 1). |
| `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGatewayHandlerTests.cs` | **UPDATE** | Re-point off the deleted local handler; keep behavior assertions. |
| `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiStructuralTests.cs` | **UPDATE** | Guardrail; remove any assertion of the deleted local handler's existence. |
| `references/Hexalith.Tenants/**/DaprAppIdHandler.cs` | **DO NOT TOUCH** | Submodule; coordinated maintainer-approval follow-up only. |

### Constraints & conventions (project-context.md / architecture.md)
- **Handler ordering:** `AddHttpMessageHandler` registers outer→inner in call order; the DAPR handler must be added **last** so it is innermost and wins (AD-18 point 3). Do not reorder it before the auth/forwarding handler.
- **Keep `Authorization` untouched** — DAPR forwards it unchanged; JWT/RBAC/tenant enforcement at the gateway must be preserved (the current handlers document this).
- **CA2007 / warnings-as-errors:** current handlers `return base.SendAsync(...)` without awaiting (no `ConfigureAwait` needed). If you await, add `.ConfigureAwait(false)`. `TreatWarningsAsErrors=true`.
- **Identity:** N/A here (no id parsing), but never introduce `Guid.TryParse` on id fields.
- **Domain-centric (AD-2):** the whole point is to *remove* per-host transport boilerplate — hosts must end with zero DAPR-header handler code. `Hexalith.EventStore.Client` is a **published package** (`tools/release-packages.json`); the new public extension is an intentional, minimal API addition — do not expose the handler type itself.
- **Style:** match the file you edit (`Client` extensions use same-line braces; the sample handlers vary). Don't add copyright headers.

### Testing standards
- **Framework:** xUnit v3 + Shouldly (`ShouldBe`), never raw `Assert.*`. Run test projects individually.
- **Evidence for AC4 is the outgoing request headers** captured via a stub `HttpMessageHandler` (see `CaptureHandler` in `SampleApiGatewayHandlerTests`). This is a Tier-1 transport unit test — the Tier-2/3 "assert persisted state-store end-state" rule (R2-A6) does **not** apply here; there is no state store in this path. Do not fabricate a Redis assertion.
- **Tiers touched:** Client.Tests (T1), Sample.Tests (T1), Admin.UI.Tests (T1) — all CI-gated.

### Previous-story intelligence
- **Story 2.3 (Sample External API Host Proof)** is where this defect was found (`_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-sample-external-api-host-proof-plan.md`; deferred-work.md spec-2-3 entry, now reconciled to AD-18 + this story). The `SampleApiGatewayHandlerTests`/`SampleApiStructuralTests` established the capture-handler and structural-test patterns to reuse.
- **Story 2.6 (Generated Command-Status Location Policy, AD-17)** is a sibling Epic-2 post-retro hardening story added the same day — independent surface (command-status `Location`), no code overlap; do not conflate.
- **Concurrency caution:** a parallel auto-dev loop is active in this repo and may auto-commit to `main`. Check `git status`/refs before committing; keep this story's diff self-contained to the files above.

### Project Structure Notes
- Handler lives in `Client/Handlers/` alongside `DomainProcessorBase`/`IDomainProcessor`; wiring in `Client/Registration/` alongside `AddEventStoreGatewayClient`. No new project. No change to `Hexalith.EventStore.Gateway` (that package is the *inbound* server-host composition, not outbound client transport).
- No AppHost/DAPR YAML change (AD-9 not triggered) — app ids `eventstore` / `eventstore-admin` are unchanged; only *how* the header is set changes.

### References
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-18 - Outbound Sidecar Control-Plane Headers Are Handler-Owned]
- [Source: _bmad-output/initiative-eventstore/archive-v6/epics.md#Story 2.7: Outbound DAPR Routing-Header Ownership]
- [Source: _bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-07-outbound-dapr-routing-header-policy.md]
- [Source: _bmad-output/implementation-artifacts/deferred-work.md#spec-2-3 DaprAppIdHandler entry (reconciled 2026-07-07)]
- [Source: src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs#AddEventStoreGatewayClient]
- [Source: samples/Hexalith.EventStore.Sample.Api/Program.cs:71-76] [Source: samples/Hexalith.EventStore.Sample.BlazorUI/Program.cs:60-64] [Source: src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs:109-115]
- [Source: _bmad-output/project-context.md#Framework-Specific Rules — outbound DAPR routing headers handler-owned/replaced (AD-18)]

## Dev Agent Record

### Agent Model Used

### Debug Log References

- 2026-07-10 — Task 1 red/green: added replacement/clear/happy-path tests; confirmed CS0246 red before the handler existed, then `dotnet test tests/Hexalith.EventStore.Client.Tests/Hexalith.EventStore.Client.Tests.csproj -c Release --no-restore` passed 538/538.
- 2026-07-10 — Task 2 red/green: ordering and argument tests confirmed the missing extension as CS1061, then the Client test project passed 541/541 after implementation.
- 2026-07-10 — Task 3 red/green: the Sample structural expectation failed against local-handler wiring, then Sample tests passed 116/116 and Admin UI tests passed 840/840 after all three host migrations and local-handler deletions.
- 2026-07-10 — Task 4 validation: replacement, token-clearing, clean-request, and Sample extension coverage passed in Client 541/541 and Sample 116/116.
- 2026-07-10 — Task 5 red/green: the new guard scanner initially failed on missing detection helpers, then Client 543/543, Sample 117/117, and Admin UI 841/841 passed with source and assembly guardrails active.
- 2026-07-10 — Task 6 gates: Release solution build succeeded with 0 warnings/errors; required Release test projects passed Client 543/543, Sample 117/117, and Admin UI 841/841; Tenants submodule diff remained empty.
- 2026-07-10 — Completion regression: `bash scripts/ci-local.sh --tier 1 --skip-build` passed all 17 configured projects (6,670 passed, 51 intentionally skipped, 0 failed); direct execution was unavailable because the checked-in script lacks execute permission.
- 2026-07-10 — Runtime topology: rebuilt and restarted Aspire with `EnableKeycloak=false`; EventStore, Admin, Admin UI, Sample API, Sample Blazor UI, and all DAPR sidecars reported Running/Healthy.

### Completion Notes List

Ultimate context engine analysis completed - comprehensive developer guide created.
- Task 1: added the internal canonical DAPR service-invocation handler with remove-then-set semantics for app id and API token headers; Client tests pass 538/538.
- Task 2: exposed the handler only through a reusable `IHttpClientBuilder` extension with AD-18 ordering documentation and app-id validation; Client tests pass 541/541.
- Task 3: migrated Sample.Api, Sample.BlazorUI, and Admin.UI to the platform extension, deleted their local handlers, updated assembly markers/comments, and added Admin.UI's direct Client reference.
- Task 4: added capturing-handler regression proof for authoritative single-value replacement and seeded-token clearing; Sample gateway registration now exercises the platform extension.
- Task 5: locked AD-18 with a production-source setter scan, host-local handler detection, and Sample/Admin assembly reflection; only the platform handler may set DAPR routing headers.
- Task 6: confirmed the coordinated Tenants follow-up without modifying the submodule and passed the clean Release build plus all three required focused suites.
- Story complete: every acceptance criterion is implemented, all 17 CI-configured Tier 1 projects are green, and the rebuilt local topology is healthy; ready for code review.

### File List

- `_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-pre-authorization-registration-and-provenance-correction-plan.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`
- `samples/Hexalith.EventStore.Sample.Api/Program.cs`
- `samples/Hexalith.EventStore.Sample.Api/Services/DaprAppIdHandler.cs` (deleted)
- `samples/Hexalith.EventStore.Sample.BlazorUI/Program.cs`
- `samples/Hexalith.EventStore.Sample.BlazorUI/Services/DaprAppIdHandler.cs` (deleted)
- `src/Hexalith.EventStore.Admin.UI/AdminUIServiceExtensions.cs`
- `src/Hexalith.EventStore.Admin.UI/Hexalith.EventStore.Admin.UI.csproj`
- `src/Hexalith.EventStore.Admin.UI/Services/DaprAppIdHandler.cs` (deleted)
- `src/Hexalith.EventStore.AppHost/Program.cs`
- `src/Hexalith.EventStore.Client/Handlers/DaprServiceInvocationHandler.cs`
- `src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs`
- `tests/Hexalith.EventStore.Client.Tests/Handlers/DaprServiceInvocationHandlerTests.cs`
- `tests/Hexalith.EventStore.Client.Tests/Registration/DaprServiceInvocationRegistrationTests.cs`
- `tests/Hexalith.EventStore.Client.Tests/Registration/DaprRoutingHeaderOwnershipGuardTests.cs`
- `tests/Hexalith.EventStore.Admin.UI.Tests/Services/DaprRoutingHeaderOwnershipTests.cs`
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGatewayHandlerTests.cs`
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGeneratedControllerRuntimeTests.cs`
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiStructuralTests.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.Api/Services/DaprAppIdHandler.cs` (not modified; coordinated maintainer-approval follow-up remains recorded in `deferred-work.md`)

## Change Log

- 2026-07-10 — Centralized outbound DAPR routing-header ownership in `Hexalith.EventStore.Client`, migrated three in-repo hosts, deleted local handlers, and added replacement plus AD-18 guardrail coverage.

## Review Findings

_Code review 2026-07-10 (bmad-code-review; 3 adversarial layers — Blind Hunter, Edge Case Hunter, Acceptance Auditor — at Opus 4.8). **Outcome: ACCEPT.** All AC1–AC7 verified met; replace semantics correct and covered by tests; Release build re-verified clean via a forced non-incremental Admin.UI rebuild (0 warnings / 0 errors). Triage: 0 decision-needed, 0 patch, 6 deferred (LOW), 4 dismissed._

**Verified false positive (dismissed):** a HIGH claim that the reordered `using` block in `AdminUIServiceExtensions.cs` triggers an SA1210 build break was disproven — a forced `dotnet build -c Release --no-incremental` ran the analyzers against the current source and produced 0 warnings / 0 errors. SA1210 is not error-effective for this host; the Dev Record's clean-build claim holds.

### Decision-needed
- (none)

### Patch
- (none)

### Deferred (LOW — non-blocking defense-in-depth hardening; not a defect in the delivered change)
- [x] [Review][Defer] Guardrail evadable by a non-`*Dapr*`-named handler or a `.Add(...)`/`const`/mixed-case setter [tests/Hexalith.EventStore.Client.Tests/Registration/DaprRoutingHeaderOwnershipGuardTests.cs:526] — the regex + reflection guards catch the realistic regression (a verbatim copy of the deleted `DaprAppIdHandler`) but not every theoretical evasion. Per the standing regex-guardrail disposition, do NOT extend the regex; consolidate under a future scoped Roslyn/convention guardrail story.
- [x] [Review][Defer] Guard `hostRoots` per-host scan is a hardcoded 3-entry list [tests/Hexalith.EventStore.Client.Tests/Registration/DaprRoutingHeaderOwnershipGuardTests.cs:543] — a future host directory is only backstopped by the repo-wide literal-`TryAddWithoutValidation` scan; same Roslyn-guardrail consolidation.
- [x] [Review][Defer] Source-scan guard enumerates `*.cs` only, missing `.razor` `@code` blocks [tests/Hexalith.EventStore.Client.Tests/Registration/DaprRoutingHeaderOwnershipGuardTests.cs:551] — theoretical; DAPR routing handlers are not authored in razor markup.
- [x] [Review][Defer] Guard tests couple to source-tree layout and use unguarded `Assembly.GetTypes()` [tests/Hexalith.EventStore.Client.Tests/Registration/DaprRoutingHeaderOwnershipGuardTests.cs:599; tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiStructuralTests.cs:33] — `RepositoryRoot()` throws (rather than skips) if run detached from the source tree; `GetTypes()` can throw `ReflectionTypeLoadException`. Minor test robustness.
- [x] [Review][Defer] New public `AddEventStoreDaprServiceInvocation` does not format-validate `appId` [src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:68] — only `ThrowIfNullOrWhiteSpace`; a whitespace/control-char `appId` from an external package consumer yields fail-fast broken routing. In-repo callers pass safe literals (`"eventstore"`/`"eventstore-admin"`); optional public-API input hardening.
- [x] [Review][Defer] `apiToken` whitespace handling inconsistent with `appId` [src/Hexalith.EventStore.Client/Handlers/DaprServiceInvocationHandler.cs:16] — `apiToken is { Length: > 0 }` forwards a whitespace-only token as authoritative; matches the prior handlers' behavior (no regression). Optional consistency nit.

### Dismissed (4)
- SA1210 build break — verified false positive (see above).
- `setterFiles.ShouldBe([single path])` "brittleness" — by design; a deliberate allow-list tripwire that SHOULD force a conscious update if a second legitimate platform setter is ever added.
- Remove/set not applied to `request.Content.Headers` — non-issue; these are request-level control headers, nothing places them on content headers, and .NET rejects them as content headers.
- AppHost `Program.cs` comment phrasing — cosmetic; comment is accurate, behavior unchanged (comment-only edit, AD-9 not triggered).


## Migrated epic acceptance criteria

**Given** the source-topology query-provenance proof is built
**When** its AppHost is compiled and started
**Then** `UseHexalithProjectReferences=true` includes the root-declared Tenants resource and the harness waits for that real resource to become healthy
**And** no nested submodule initialization or package-mode topology substitution is required.

**Given** sample and Tenants domain-service registrations are loaded
**When** operational metadata is derived
**Then** every configured sample binding maps to an actually hosted `counter` or `greeting` domain, `admin:query-types:tenants` contains `list-tenants`, and genuine endpoint, payload, capability, or transport failures still suppress the derived index atomically
**And** absent or invalid metadata never becomes partial success.

**Given** the live persisted-path proof starts from cleared prior operational-index state
**When** the Tenants `list-tenants` route executes
**Then** the response is HTTP `200` with `HandlerComputed` provenance, no ETag or projection-version leakage, and persisted `admin:query-types:tenants` evidence confirms the handler capability
**And** the evidence cannot be satisfied by an HTTP-only assertion or mock call count.

**Given** Story 1.20 is incomplete, blocked, or non-authorizing
**When** this correction and its focused proof pass
**Then** Story 2.7 may complete without changing any Tenants, EventStore, or Builds dependency identity and existing rollback paths remain intact
**And** the correction itself does not authorize a gitlink, package, container, or deployment migration.

**Given** later compatibility work requires consumer behavior, deployment-topology, or approved-identity changes
**When** that work is identified
**Then** it is routed to Story 2.12 or another separately approved unit
**And** Story 2.7's EventStore-only scope is not silently broadened.

**Given** Story 2.7 completion evidence is reviewed
**When** the committed correction and later exact-candidate gate are traced
**Then** `fd8ab24da230058f2f239765b68d5e0a135b4b76` is present in the accepted runtime ancestry and the complete source integration lane remains green at 279/279
**And** historical references to the former outbound-header identifier remain distinguishable from this active story.

## Prior builds


### 2-7-tenants-compatibility-and-package-mode-validation.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/2-7-tenants-compatibility-and-package-mode-validation.md

# Story 2.7: Pre-Authorization Registration And Provenance Correction

Status: done

This child owns only the EventStore registration/proof-harness correction required before
Story 1.20 can select a runtime. It changes no Tenants, EventStore, or Builds dependency
identity. Authorized Tenants source/package adoption is owned by Story 2.12.

## Activation And Current Identity Gap

This story is the Story 1.20 prerequisite. It may correct only EventStore-owned
registration/proof-harness behavior and may not change Tenants, EventStore, or Builds
dependency identities. Story 2.12 remains `backlog` until Story 1.20 durably records
`final_decision: available`, `authorize_consumer_migration: true`, a 40-hex
`tested_runtime_sha`, named owner approval, and the approved package version and SHA-256
inventory.

At the 2026-07-17 audit, Tenants pins EventStore source commit
`a48580b1c8e43e2dd434771400c0d8008587d040` and Builds commit
`87d76ba79309f5ba86bd6cea7f2105100cabde09`, whose EventStore package version is `3.67.3`.
Neither identity is Story-1.20-approved migration evidence. Story 2.7 leaves both unchanged;
Story 2.12 owns their later authorized adoption. Current EventStore HEAD, a tag, or an
unapproved package version cannot substitute for the packet.

## Reproduced Pre-Authorization Blocker

At exact EventStore commit `772cdfefa8163704de0f57042af5b0507c1ac771`, the proof
packet's original package-mode integration build was invalid: it compiled the AppHost
without the conditional `tenants` resource, then waited for that absent resource. Rebuilding
the exact query-provenance E2E in source mode corrected the topology and failed twice at the
real assertion with HTTP 404 / `query_projection_missing`.

The source-mode logs show successful operational-metadata HTTP responses for Tenants. The
actual failure is the merged EventStore registration set: base `appsettings.json` still
registers sample domains `orders` and `inventory`, while the current sample service hosts
only `counter` and `greeting`. An absent configured binding makes
`AdminOperationalIndexHostedService` set `HasFailures`, log Event 6101, and atomically skip
all derived index writes. This also suppresses `admin:query-types:tenants`, so
`HandlerAwareQueryRouter` sees no `list-tenants` handler capability and falls back to a
nonexistent projection.

The correction must reconcile the stale sample registrations or their environment scope
without converting genuine endpoint, payload, capability, or transport failures into
partial success. The live source-topology test must then prove handler routing and
`HandlerComputed` provenance. This correction does not authorize a gitlink, package, or
container migration.

## Acceptance Boundary

1. Given the current EventStore source topology, when the live query-provenance E2E starts,
   then the AppHost is compiled with `UseHexalithProjectReferences=true`, the root-declared
   Tenants resource exists and becomes healthy, and no nested submodule initialization is
   required.
2. Given the configured sample and Tenants bindings, when operational metadata is loaded,
   then every configured binding maps to a domain actually hosted by its selected service,
   genuine metadata failures remain fail-closed, `admin:query-types:tenants` contains
   `list-tenants`, and the exact E2E returns 200 with `HandlerComputed` provenance and no
   projection validator leakage.
3. Given Story 1.20 is blocked, non-authorizing, incomplete, or lacks any required source,
   package, or approval identity, when AC1, AC2, and the scoped fail-closed boundary are
   satisfied, then Story 2.7 may enter `review` without changing any Tenants, EventStore, or
   Builds dependency identity, and existing rollback paths remain intact. Story 1.20
   authorization is not a prerequisite for review of this pre-authorization correction.
4. Given any compatibility failure beyond the scoped EventStore registration/harness correction
   requires a consumer behavioral or deployment-topology change, when it is found,
   then this story fails closed and routes that change to Story 2.12 when it belongs to
   authorized identity adoption, or to another separately approved story, instead of
   broadening Story 2.7 silently.

## Handoff

The pre-authorization correction closes the live source-topology prerequisite without any
dependency migration and may enter review while Story 1.20 remains non-authorizing. Story
1.20 then selects and approves the exact runtime identities. Story 2.12 alone owns the later
Tenants commit, source/package adoption, maintainer approval, and verification evidence.

## Review Findings

- [x] [Review][Patch] Story enters review while the AC1-AC2 correction and live proof remain open [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:98]
- [x] [Review][Patch] Out-of-scope dependency pointers change and Builds downgrades the EventStore version [references/Hexalith.Builds:1]
- [x] [Review][Patch] The authoritative migration crosswalk contradicts the Story 2.7 split and omits Story 2.12 [_bmad-output/initiative-eventstore/archive-v6/planning/story-id-migration-2026-07-15.md:46]
- [x] [Review][Patch] The epic plan references an untracked sprint-change proposal [_bmad-output/initiative-eventstore/archive-v6/epics.md:30]
- [x] [Review][Patch] The CI source-mode guard can pass a skipped or token-only job [tests/Hexalith.EventStore.Contracts.Tests/Packaging/ReleasePackageManifestTests.cs:185]

## Completion Evidence

- The base EventStore configuration no longer registers stale `orders` or `inventory`
  sample domains. Development configuration resolves exactly the hosted `counter` and
  `greeting` sample domains; the focused AppHost configuration lane passes 4/4.
- The exact Debug source-topology E2E, built with
  `UseHexalithProjectReferences=true`, passes 1/1. It stops EventStore, deletes the prior
  Redis state, restarts EventStore, observes HTTP 200 with `HandlerComputed` provenance and
  no projection-validator leakage, and reads freshly persisted
  `admin:query-types:tenants` state containing `list-tenants`.
- Genuine metadata failures remain atomic and fail closed; the correction changes only the
  stale registration boundary and the proof harness.
- The release-manifest/CI guard lane passes 22/22, including rejection of skipped and
  token-only Tenants source-mode jobs.
- The five out-of-scope dependency gitlinks match their pre-review identities. Effective
  EventStore `Version` and `PackageVersion` are restored to `3.68.1`; no Tenants identity
  changed and no nested submodule was initialized.
- The migration crosswalk includes Story 2.12 and records Story 2.7 as EventStore-only; the
  referenced 2026-07-17 sprint-change proposal is tracked.
- This evidence is from the reviewed working tree based on
  `5afbe0b4fb89620344c515ea007df4a162913574`. Story 1.20 must still rerun its complete gate
  at one exact clean committed candidate SHA before it can authorize migration.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR4 in the approved v6 planning sources.
- R6 — FR15 in the approved v6 planning sources.
- R21 — NFR12 in the approved v6 planning sources.
- R25 — NFR16 in the approved v6 planning sources.
