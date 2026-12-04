---
baseline_commit: 1f3ae82282e177423afb523d2c3b49d9cc33f837
ticket: 6
status: done
type: feature
v6_key: 2-6-tenants-ui-client-library-alignment-and-ux-evidence
---

# Story 2.6: Generated Command-Status Location Policy

Status: done

<!-- Note: Validation is optional. Run validate-create-story for quality check before dev-story. -->

## Story

As an external API consumer,
I want a generated command's `202 Accepted` to point me at a status resource I can actually reach — or at nothing — never at a dangling URL,
so that I never poll a `404` status link and my client's base authority stays correct.

## Acceptance Criteria

1. **Runtime seam (Client, request-time resolution).** A new command-status Location builder lives in `Hexalith.EventStore.Client` (namespace `Hexalith.EventStore.Client.Gateway`): a **public** `ICommandStatusLocationBuilder` with `bool TryBuild(string statusKey, out string? location)`, plus a **public** `CommandStatusLocationOptions { Uri? GatewayStatusBase }`. The **internal** default implementation returns an **absolute** `{GatewayStatusBase}/api/v1/commands/status/{Uri.EscapeDataString(statusKey)}` and `true` when a base is configured, and `false` (with `location = null`) when it is not; it is unit-tested in `Client.Tests` (which already has `InternalsVisibleTo` to the Client assembly). It is registered **fail-closed by default** (`TryAddSingleton`) by `AddEventStoreGatewayClient`, so any host that wires the gateway client can construct a generated command controller without extra configuration and defaults to emitting no `Location`.

2. **Configured host → absolute `Location`.** When a gateway status base is configured, a generated command controller's `202 Accepted` emits `Location: {gatewayStatusBase}/api/v1/commands/status/{statusKey}` (RFC 7231 absolute), resolved at request time through the injected builder — never a compile-time constant. `statusKey` is the single gateway-owned tracking field on `SubmitCommandResponse` (today `CorrelationId`), referenced **once**, with **no** hard-coded assumption that `CorrelationId == MessageId`.

3. **Unconfigured host → fail-closed.** When no gateway status base is configured, the generated `202 Accepted` emits `Retry-After: 1` and **no** `Location` header. A relative `/api/v1/commands/status/...` URL is **never** emitted under any configuration (AD-17 fail-closed). The `202` body still carries the tracking key (`SubmitCommandResponse.CorrelationId`).

4. **Failure path unchanged.** A generated command that fails at the gateway maps the gateway problem response and emits **no** `Location` header (existing behavior preserved; `Retry-After` on the retryable-failure path is untouched).

5. **Emitter change with no CS9113 regression.** `RestApiControllerEmitter` emits the injected `ICommandStatusLocationBuilder` into the generated controller's primary constructor **only when the controller emits at least one command action** (query-only controllers are unchanged and must not gain an unread parameter — `TreatWarningsAsErrors=true` promotes CS9113 to a build break). The command action emits `if (statusLocationBuilder.TryBuild(__hexalithResponse.CorrelationId, out string? __hexalithStatusLocation)) Response.Headers["Location"] = __hexalithStatusLocation;`; the hard-coded relative `"/api/v1/commands/status/"` string literal is removed from the emitter.

6. **Tests replaced (generator-output + runtime), all call sites updated.** The pre-existing relative-string assertions in `RestApiControllerGenerationTests` and `RestApiGeneratedControllerErrorSemanticsTests` are **replaced** by policy assertions: absolute-when-configured, header-absent-when-unconfigured, and never-a-relative-URL. Every generated-controller construction site that assumes a single-argument constructor is updated for the new DI surface (source-string literal in `RestApiControllerGenerationTests`; both `Activator.CreateInstance(controllerType, gateway)` call sites).

7. **Sample host demonstrates both states.** The Sample external API host (`Sample.Api`) wires the option so it is configurable, defaulting fail-closed; `SampleApiGeneratedControllerRuntimeTests` proves, against the **real compiled** Sample controller, both configured (absolute `Location`) and unconfigured (no `Location`) behavior.

8. **Ledger closed + green gates.** The two command-status `Location` deferred-work entries (spec-2-2 and spec-2-3, currently `status: scheduled (2026-07-07).`) are flipped to `RESOLVED … by Story 2.6`. Release build is clean and all configured focused tests pass — `Client.Tests`, `RestApi.Generators.Tests`, and `Sample.Tests` — with no CA2007 / warnings-as-errors regressions. **Out of scope (do not touch):** FR27 command-status re-keying (Epic 4); rest-generator-hardening items S1/S3/S4/S5/S6; the `references/Hexalith.Tenants` submodule.

## Tasks / Subtasks

- [x] **Task 1 — Client runtime seam** (AC: 1)
  - [x] Add `src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationOptions.cs` — `public sealed class CommandStatusLocationOptions { public Uri? GatewayStatusBase { get; set; } }`. Mirror the auto-property + XML-doc style of `Gateway/EventStoreGatewayClientOptions.cs`.
  - [x] Add `src/Hexalith.EventStore.Client/Gateway/ICommandStatusLocationBuilder.cs` — `public interface ICommandStatusLocationBuilder { bool TryBuild(string statusKey, [NotNullWhen(true)] out string? location); }` (`using System.Diagnostics.CodeAnalysis;`). The interface **must be public** — the generated controller references it by type name.
  - [x] Add `src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationBuilder.cs` — `internal sealed class CommandStatusLocationBuilder(IOptions<CommandStatusLocationOptions> options) : ICommandStatusLocationBuilder`. `TryBuild`: `ArgumentException.ThrowIfNullOrWhiteSpace(statusKey)`; capture `options.Value.GatewayStatusBase`; if null → `location = null; return false;`; else `location = base.AbsoluteUri.TrimEnd('/') + "/api/v1/commands/status/" + Uri.EscapeDataString(statusKey); return true;`. Keep the impl `internal` (registered via the extension; minimizes the published Client package's public surface — same posture as Story 2.7's handler).
  - [x] In `src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs` `AddEventStoreGatewayClient` (lines 28-43), add `services.TryAddSingleton<ICommandStatusLocationBuilder, CommandStatusLocationBuilder>();` before the `return` (add `using Microsoft.Extensions.DependencyInjection.Extensions;`). This guarantees the fail-closed default is always resolvable in any generated-controller host.
  - [x] Add a convenience extension in the same file: `public static IServiceCollection AddEventStoreCommandStatusLocation(this IServiceCollection services, Uri gatewayStatusBase)` — `ThrowIfNull` both args; reject a non-absolute or non-http/https URI with a support-safe `ArgumentException`; `services.Configure<CommandStatusLocationOptions>(o => o.GatewayStatusBase = gatewayStatusBase)`; `services.TryAddSingleton<ICommandStatusLocationBuilder, CommandStatusLocationBuilder>()`; return `services`. Mirror the absolute-origin validation shape of `samples/Hexalith.EventStore.Sample.Api/Services/DaprHttpEndpointResolver.cs:20-55`.
  - [x] Add `tests/Hexalith.EventStore.Client.Tests/Gateway/CommandStatusLocationBuilderTests.cs` (Tier 1) constructing the **real internal** `CommandStatusLocationBuilder` via `new CommandStatusLocationBuilder(Options.Create(new CommandStatusLocationOptions { GatewayStatusBase = ... }))` — mirror `tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs:27`. Assert: configured base → absolute URL + `true`; no base → `false` and `location is null`; key escaping (`Uri.EscapeDataString`); trailing-slash base composes exactly one `/`. This is where the composition logic is proven; the generator/Sample runtime tests only need a fake (Tasks 3-4).

- [x] **Task 2 — Generator emitter change** (AC: 2, 3, 4, 5)
  - [x] `src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs` `AppendControllerStart` (lines 214-233): make the emitted primary constructor conditional. Pass a `bool hasCommandActions` into `AppendControllerStart` (compute it in `Emit` as `emittedMessages.Any(m => m.IsCommand)` and thread it through). Emit `(IEventStoreGatewayClient gateway, ICommandStatusLocationBuilder statusLocationBuilder) : ControllerBase` when `hasCommandActions`, else the current `(IEventStoreGatewayClient gateway) : ControllerBase`. **No new emitted `using`** — `AppendHeader` (line 201) already emits `using Hexalith.EventStore.Client.Gateway;`.
  - [x] `AppendCommandAction` (lines 235-281): **keep** line 272 (`Response.Headers["Retry-After"] = "1";`). **Replace** line 273 (the relative-string `Location`) with the builder call:
    ```
    if (statusLocationBuilder.TryBuild(__hexalithResponse.CorrelationId, out string? __hexalithStatusLocation))
    {
        Response.Headers["Location"] = __hexalithStatusLocation;
    }
    ```
    Keep line 274 (`return Accepted(__hexalithResponse);`). Do not touch the `MapGatewayException` failure path (lines ~577-580) — it already emits no `Location` and sets its own `Retry-After`.
  - [x] Confirm the emitted URL escaping now lives in the builder (`Uri.EscapeDataString` moved out of the generated code); the generated call passes the **raw** `__hexalithResponse.CorrelationId`. Single reference to the status key = AC 2 "single-sourced, no `CorrelationId == MessageId` assumption".

- [x] **Task 3 — Generator tests (output + runtime)** (AC: 6)
  - [x] `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiControllerGenerationTests.cs`: update the constructor source-string literal at **line 32** to include `, ICommandStatusLocationBuilder statusLocationBuilder`. **Keep** the `Retry-After` assertions (lines 64, 486). **Replace** the relative-`Location` assertions (lines 65, 487): assert the source `ShouldContain("statusLocationBuilder.TryBuild(__hexalithResponse.CorrelationId, out")` and `ShouldNotContain("\"/api/v1/commands/status/\"")` (no hard-coded relative literal remains in generated source). Add a query-only-contract case (or verify an existing one) asserting the generated controller constructor **omits** `statusLocationBuilder` and the project still builds (guards the CS9113 conditional from AC 5).
  - [x] `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.cs`: update `CreateController` (line 802-824; `Activator.CreateInstance(controllerType, gateway)` at **line 817**) to also pass an `ICommandStatusLocationBuilder`; make it accept the builder (default a fail-closed one) so callers can pass a configured or unconfigured instance. **This project has no `InternalsVisibleTo` to the Client assembly** — construct via a tiny local **fake implementing the public `ICommandStatusLocationBuilder`** (configured fake → returns a fixed absolute URL + `true`; unconfigured fake → `location = null; return false`), NOT the internal `CommandStatusLocationBuilder`. Split/parameterize the `202` success test (`CommandAction_ValidBody_...`, lines 768-800; assertions at 797-799): (a) **configured** → `headers["Location"].ToString().ShouldBe("https://gateway.example/api/v1/commands/status/01KTESTCOMMANDSTATUS000000")` and `headers["Location"].ToString().ShouldNotStartWith("/")`; (b) **unconfigured** → `headers.ContainsKey("Location").ShouldBeFalse()` with `headers["Retry-After"].ToString().ShouldBe("1")`. Leave the gateway-failure no-`Location` test (lines 764-765) intact.
  - [x] Test harness reference: `RestApiGeneratorTestHarness` drives the generator via `CSharpGeneratorDriver` and `GetGeneratedSource(runResult, ".Controller.g.cs")`; `FakeEventStoreGatewayClient` default-returns `new SubmitCommandResponse("01KTESTCOMMAND000000000000")` when no handler is set.

- [x] **Task 4 — Sample host wiring + runtime proof** (AC: 7)
  - [x] `samples/Hexalith.EventStore.Sample.Api/Program.cs` (DI region lines 66-76): after `AddEventStoreGatewayClient(...)`, read an optional absolute config value (e.g. `builder.Configuration["EventStore:GatewayStatusBase"]`); when present and a valid absolute http/https URI, call `builder.Services.AddEventStoreCommandStatusLocation(uri)`. When absent, do nothing — the fail-closed default from `AddEventStoreGatewayClient` applies. Keep the change minimal; do not alter the DAPR/bearer-forwarding wiring.
  - [x] `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGeneratedControllerRuntimeTests.cs`: update `CreateController` (lines 375-388; `Activator.CreateInstance(controllerType, gateway)` at **line 381**) to pass an `ICommandStatusLocationBuilder` — again a **local fake of the public interface** (Sample.Tests has no Client-internals access). Replace the relative-`Location` assertions in `IncrementCounter_WhenBodyMatchesRoute_...` (lines 177-179) and `CounterCommands_WhenBodiesMatchRoute_...` (lines 213-215): prove **configured** (absolute `{base}/api/v1/commands/status/{statusId}`) and **fail-closed** (no `Location`, `Retry-After == "1"`) against the real compiled `Hexalith.EventStore.Sample.Api.Generated.CounterRestController`. This is the AC-7 demonstration.
  - [x] Do **not** regress the sibling `SampleApiGatewayHandlerTests` / structural tests — those belong to Story 2.7's surface; if the generated-controller construction signature is referenced there, update mechanically without changing their intent. *(Updated `SampleApiStructuralTests.CounterRestController_IsOnlyGeneratedControllerAndUsesGatewayBoundary` ctor-parameter assertion mechanically: now asserts both `IEventStoreGatewayClient` + `ICommandStatusLocationBuilder`.)*

- [x] **Task 5 — Close ledger entries + gates** (AC: 8)
  - [x] `_bmad-output/implementation-artifacts/deferred-work.md`: flip the **spec-2-2** entry (lines 135-138, summary "hard-code `/api/v1/commands/status/{id}` as a relative status `Location`") and the **spec-2-3** entry (lines 152-155, summary "Sample API command success responses expose the generator's relative … status location") from `status: scheduled (2026-07-07).` to a `**RESOLVED <date> by Story 2.6**` form (mirror the existing resolved entries at lines 5 and 173). Do not modify DW-2, DW-3, or any query-ETag/freshness entries.
  - [x] Leave a `File List` note that rest-generator-hardening backlog item **S2** is now enforced here (its S1/S3/S4/S5/S6 siblings remain open under their action item). Do not edit the backlog file's other items.
  - [x] Run gates: `dotnet build Hexalith.EventStore.slnx -c Release`; `dotnet test tests/Hexalith.EventStore.Client.Tests/`; `dotnet test tests/Hexalith.EventStore.RestApi.Generators.Tests/`; `dotnet test tests/Hexalith.EventStore.Sample.Tests/`. All green, no CA2007 / warnings-as-errors regressions.

## Dev Notes

### What this is (and is not)
- **Governed by architecture invariant AD-17** — *Generated Command-Status Location Is Absolute, Gateway-Authoritative, And Fail-Closed* (`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md:194-206`). This story implements AD-17 verbatim. Full rationale + decision record: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-07-generated-api-command-status-location-policy.md`.
- **This story absorbs rest-generator-hardening item S2** (`_bmad-output/initiative-eventstore/backlog/rest-generator-hardening.md:48`) — S2 was blocked on this policy; it is enforced here and nowhere else. The other Second-Wave items (S1 request-size limit, S3 safe query `ArgumentException` text, S4 rejection extension allowlist, S5 tenant-source handling, S6 `RestQueryBinding` reconciliation) stay in the backlog under their own action item — **do not** pull them in.
- **Honest severity (Epic 1 retro R1-A8 — don't overstate).** The defect is real and test-corroborated: a dedicated external API host (e.g. `Sample.Api`) maps only generated controllers + default endpoints, so the emitted **relative** `/api/v1/commands/status/{id}` resolves against the *external host* (not the gateway) and `404`s. It is a correctness/dangling-route fix, not a security-CRITICAL. Frame the commit as `fix(generators): …`. The new public Client seam (`ICommandStatusLocationBuilder`, `CommandStatusLocationOptions`, `AddEventStoreCommandStatusLocation`) is a **minimal, backward-compatible** additive API — `AddEventStoreGatewayClient` auto-registers the fail-closed default, so existing hosts keep building and behave fail-closed until they opt in.

### Root defect (pre-existing pattern)
`RestApiControllerEmitter.AppendCommandAction` emits a compile-time **relative** URL: `Response.Headers["Location"] = "/api/v1/commands/status/" + Uri.EscapeDataString(__hexalithResponse.CorrelationId);` (`RestApiControllerEmitter.cs:273`). Three defects (all corroborated by tests + the deferred ledger):
1. **Dangling route (404):** the external host never maps `/api/v1/commands/status/...`.
2. **Wrong authority + relative form:** that route is served by the **platform gateway** (`CommandStatusController`, `[Route("api/v1/commands/status")]` → `[HttpGet("{correlationId}")]`). The platform's own `CommandsController.Submit` deliberately builds an **absolute** URI (`CommandsController.cs:125-126`, "RFC 7231: Location header should be absolute URI"). The generated host cannot copy that trick — `{Request.Scheme}://{Request.Host}` is the *external host's* authority, not the gateway's — hence a request-time runtime option.
3. **Status-key ambiguity:** the platform sets `CorrelationId = string.IsNullOrWhiteSpace(request.CorrelationId) ? request.MessageId : request.CorrelationId` (`CommandsController.cs:118`). FR27/Epic 4 re-keys command status/archive by `MessageId`. AD-17 pins the policy to *the single tracking field on the response* (`SubmitCommandResponse.CorrelationId`) so the value migrates transparently when Epic 4 re-keys — **do not** introduce any `MessageId`-based composition here.

### Design decision (settles the proposal's open choice)
The proposal offered two seams — an options class **or** an `ICommandStatusLocationBuilder`. **Use the builder**, matching the proposal's emitted-code sketch `builder.TryBuild(statusKey, out var uri)`: it centralizes URL composition + `Uri.EscapeDataString` + trailing-slash handling in one unit-testable place in `Hexalith.EventStore.Client`, keeps the generated code to a single `if`, and lets the generated controller depend on one injected interface. `CommandStatusLocationOptions.GatewayStatusBase` is the config surface; `CommandStatusLocationBuilder` is the default impl; both live in `Hexalith.EventStore.Client.Gateway` (namespace already imported by the generated header). This mirrors the established `EventStoreGatewayClientOptions` idiom (`services.Configure(...)` bound + `IOptions<T>` consumed).

> **Why not reuse `EventStoreGatewayClientOptions.BaseAddress`?** That base is the **DAPR sidecar origin** used for outbound gateway calls, not the browser-facing gateway authority a client would poll. It is not reusable as `gatewayStatusBase`; a distinct option is intentional.

### The DI-arity trap (must-read — three call sites + one warning)
Adding a second constructor parameter to the generated controller breaks anything that assumes arity 1. You **must** update all four:
| Site | File:line | Fix |
| --- | --- | --- |
| Source-string literal | `tests/…/RestApiControllerGenerationTests.cs:32` | Append `, ICommandStatusLocationBuilder statusLocationBuilder` to the expected ctor string. |
| Reflection construct | `tests/…/RestApiGeneratedControllerErrorSemanticsTests.cs:817` | `Activator.CreateInstance(controllerType, gateway, statusLocationBuilder)`. |
| Reflection construct | `tests/…/SampleApiGeneratedControllerRuntimeTests.cs:381` | Same — pass a builder. |
| **CS9113 / warnings-as-errors** | generated query-only controllers | Emit the param **only when a command action exists** (AC 5). An unread primary-ctor param is `CS9113` → build break under `TreatWarningsAsErrors=true`. `gateway` is always used (query actions call `gateway.SubmitQueryAsync`); `statusLocationBuilder` is used only by command actions. |

### Files being changed
| File | Change | Notes |
| --- | --- | --- |
| `src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationOptions.cs` | **NEW** | Public `Uri? GatewayStatusBase`. |
| `src/Hexalith.EventStore.Client/Gateway/ICommandStatusLocationBuilder.cs` | **NEW** | **Public** interface — generated controller references it by type. |
| `src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationBuilder.cs` | **NEW** | `internal sealed`; composes absolute URL, escapes key, fail-closed when base null. |
| `src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs` | **UPDATE** | `AddEventStoreGatewayClient` (28-43) adds `TryAddSingleton` fail-closed default; new `AddEventStoreCommandStatusLocation(services, Uri)`. |
| `src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs` | **UPDATE** | `AppendControllerStart` (214-233) conditional ctor param; `AppendCommandAction` (235-281) replace line 273; thread `hasCommandActions` from `Emit`. |
| `samples/Hexalith.EventStore.Sample.Api/Program.cs` | **UPDATE** | Optional config read → `AddEventStoreCommandStatusLocation`; default fail-closed. |
| `tests/Hexalith.EventStore.Client.Tests/Gateway/CommandStatusLocationBuilderTests.cs` | **NEW** | Unit-test the real internal builder (has `InternalsVisibleTo`). |
| `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiControllerGenerationTests.cs` | **UPDATE** | ctor literal (32), keep Retry-After (64/486), replace Location strings (65/487), query-only case. |
| `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.cs` | **UPDATE** | `CreateController` (817) + `202` test (768-800) configured/unconfigured. |
| `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGeneratedControllerRuntimeTests.cs` | **UPDATE** | `CreateController` (381) + Location assertions (177-179, 213-215) configured/fail-closed. |
| `_bmad-output/implementation-artifacts/deferred-work.md` | **UPDATE** | Close spec-2-2 (135-138) and spec-2-3 (152-155) Location entries. |
| `references/Hexalith.Tenants/**` | **DO NOT TOUCH** | Submodule; inherits the fail-closed default automatically (it calls `AddEventStoreGatewayClient`). Configuring its base is a coordinated maintainer follow-up (Story 2.4 lineage), not this story. |

### Constraints & conventions (project-context.md / architecture.md)
- **Generated code style:** file-scoped namespaces, nullable, `ConfigureAwait(false)` on awaited calls, warnings-as-errors. The builder call is synchronous (no `await`, no `ConfigureAwait`). `SubmitCommandAsync` already has `.ConfigureAwait(false)` — leave it.
- **`Hexalith.EventStore.Client` is a published package** (`tools/release-packages.json`). Keep the new public surface minimal: interface + options public; impl `internal`; one extension method. Same restraint as Story 2.7.
- **Identity:** the status key is a string tracking field — never `Guid.TryParse`/`Ulid.TryParse` it here; pass it through and let `Uri.EscapeDataString` handle it.
- **No `.sln`; `.slnx` only.** No copyright headers. `_camelCase` private fields, `I`-prefixed interface, Allman braces where the file uses them (Client extensions use same-line braces — match the file you edit).
- **AD-3 / AD-4:** the status resource belongs to the **gateway**; the generated host maps **no** command-status route of its own. Do not add a pass-through status controller to `Sample.Api`.
- **AD-9 not triggered:** no AppHost/DAPR YAML change; app ids unchanged. Only *how/whether* the `Location` header is set changes.

### Testing standards
- **xUnit v3 + Shouldly** (`ShouldBe`, `ShouldContain`, `ShouldNotStartWith`), never raw `Assert.*`. Run test projects individually.
- **Evidence is the emitted source string (output tests) and the outgoing HTTP response headers (runtime tests)** — this is a controller/transport surface, not a state-store path, so the Tier-2/3 "assert persisted Redis/CloudEvent end-state" rule (R2-A6 / AD-12) does **not** apply; do not fabricate a state-store assertion. AD-12 here means *generator-output + runtime tests*, which this story delivers.
- **Both behaviors must be asserted** (configured absolute; unconfigured absent) plus the negative (never relative, `ShouldNotStartWith("/")`), on both the abstract generator test and the real compiled Sample controller.
- **Internal-vs-fake split (avoids an `InternalsVisibleTo` rabbit hole):** `Client.Tests` has `InternalsVisibleTo` to the Client assembly → it unit-tests the **real** `internal CommandStatusLocationBuilder` directly via `Options.Create(...)`. `RestApi.Generators.Tests` and `Sample.Tests` reference Client as a **project but without internals access** → they construct generated controllers with a **local fake of the public `ICommandStatusLocationBuilder`**, never the internal impl. Do not add new `InternalsVisibleTo` entries.
- **Tiers touched:** `Client.Tests` (T1, CI-gated), `RestApi.Generators.Tests` (T1, CI-gated), and `Sample.Tests` (T1, CI-gated).

### Previous-story intelligence
- **Stories 2.2 (generator emission) and 2.3 (Sample host proof)** are **done/frozen**. The relative-`Location` behavior they shipped **is** superseded — that supersession is carried *explicitly* by this new story and the named test edits, not by a silent change to a closed story (**Story Rewrite Gate satisfied**; see the policy proposal §2). Specs: `spec-2-2-…md`, `spec-2-3-…md`; ledger entries reconciled to AD-17 + this story.
- **Story 2.7 (Outbound DAPR Routing-Header Ownership, AD-18)** is a sibling Epic-2 post-retro hardening story added the same day, `ready-for-dev`. It touches `Sample.Api/Program.cs`, `Sample.BlazorUI`, `Admin.UI`, `Client/Registration/EventStoreServiceCollectionExtensions.cs`, and `Sample.Tests`. **Overlap risk:** both stories edit `EventStoreServiceCollectionExtensions.cs`, `Sample.Api/Program.cs`, and files under `tests/…/Sample.Tests/SampleApi/`. Coordinate edits (additive, non-conflicting: 2.7 adds a DAPR handler + wiring; 2.6 adds the command-status option + builder). Do not delete or move 2.7's `DaprAppIdHandler`/wiring as part of this story.
- **Concurrency caution:** a parallel auto-dev loop may auto-commit/push to `main` and absorb uncommitted edits. Check `git status`/refs before committing; keep this story's diff scoped to the files above.

### Project Structure Notes
- New Client types live in `src/Hexalith.EventStore.Client/Gateway/` alongside `EventStoreGatewayClientOptions.cs`; wiring in `Client/Registration/` alongside `AddEventStoreGatewayClient`. No new project.
- The generated controller namespace is RootNamespace + `.Generated` (e.g. `Hexalith.EventStore.Sample.Api.Generated.CounterRestController`), resolved by `RestApiNamespaceResolver`.
- `SubmitCommandResponse` has two shapes: the Contracts base (`src/Hexalith.EventStore.Contracts/Commands/SubmitCommandResponse.cs:11-13` — `CorrelationId`, optional `ResultPayload`, **no `MessageId`**) which the generated controller + gateway client use, and a Models compat wrapper in the platform host. `statusKey = .CorrelationId` on both.

### References
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-17 - Generated Command-Status Location Is Absolute, Gateway-Authoritative, And Fail-Closed] (lines 194-206)
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-3] (61-65) · [Source: …#AD-4] (67-71) · [Source: …#AD-10] (103-107) · [Source: …#AD-12] (115-119) · [Source: …#Consistency Conventions — Command status] (233)
- [Source: _bmad-output/initiative-eventstore/archive-v6/epics.md#Story 2.6: Generated Command-Status Location Policy] (770-805)
- [Source: _bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-07-generated-api-command-status-location-policy.md]
- [Source: _bmad-output/initiative-eventstore/backlog/rest-generator-hardening.md#S2] (48, 54, 62, 67)
- [Source: src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs#AppendCommandAction] (235-281, Location line 273) · [#AppendControllerStart] (214-233) · [#AppendHeader] (201)
- [Source: src/Hexalith.EventStore/Controllers/CommandsController.cs] (118 CorrelationId default, 125-126 RFC 7231 absolute) · [Source: src/Hexalith.EventStore/Controllers/CommandStatusController.cs] (route `api/v1/commands/status`, `[HttpGet("{correlationId}")]`)
- [Source: src/Hexalith.EventStore.Contracts/Commands/SubmitCommandResponse.cs:11-13]
- [Source: src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs#AddEventStoreGatewayClient] (28-43) · [Source: src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClientOptions.cs] (6-31) · [Source: src/Hexalith.EventStore.Client/Hexalith.EventStore.Client.csproj:9 — InternalsVisibleTo Client.Tests]
- [Source: tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs:27 — Options.Create(new …Options()) precedent]
- [Source: samples/Hexalith.EventStore.Sample.Api/Program.cs] (66-76) · [Source: samples/Hexalith.EventStore.Sample.Api/Services/DaprHttpEndpointResolver.cs] (20-55)
- [Source: tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiControllerGenerationTests.cs] (32, 64-65, 486-487) · [Source: …/RestApiGeneratedControllerErrorSemanticsTests.cs] (768-800, 797-799, 817, 764-765) · [Source: tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGeneratedControllerRuntimeTests.cs] (177-179, 213-215, 375-388)
- [Source: _bmad-output/implementation-artifacts/deferred-work.md] (spec-2-2 entry 135-138; spec-2-3 entry 152-155)
- [Source: _bmad-output/project-context.md#Framework-Specific Rules — DAPR abstracts state; gateway is the policy boundary]

## Dev Agent Record

### Agent Model Used

claude-opus-4-8[1m] (Claude Opus 4.8, 1M context) — bmad-dev-story workflow.

### Debug Log References

- `dotnet test tests/Hexalith.EventStore.Client.Tests/` → **527/527** passed (includes 7 new `CommandStatusLocationBuilderTests` cases against the real internal builder).
- `dotnet test tests/Hexalith.EventStore.RestApi.Generators.Tests/` → **110/110** passed (was 108; +split configured/unconfigured 202 test, +query-only CS9113 guard).
- `dotnet test tests/Hexalith.EventStore.Sample.Tests/` → **116/116** passed (was 115; +fail-closed increment test; structural ctor-arity assertion updated mechanically).
- `dotnet build Hexalith.EventStore.slnx -c Release` → **Build succeeded. 0 Warning(s), 0 Error(s).** (Server.Tests included in the slnx and clean in Release; no CA2007 regression introduced.)

### Completion Notes List

Implements architecture invariant **AD-17** (Generated Command-Status Location Is Absolute, Gateway-Authoritative, And Fail-Closed) verbatim. Absorbs rest-generator-hardening Second-Wave item **S2**; S1/S3/S4/S5/S6 remain open under their own action item.

- ✅ **AC1 — Client runtime seam.** New public `ICommandStatusLocationBuilder` + public `CommandStatusLocationOptions { Uri? GatewayStatusBase }` + `internal sealed CommandStatusLocationBuilder`, all in `Hexalith.EventStore.Client.Gateway`. `AddEventStoreGatewayClient` `TryAddSingleton`s the builder **fail-closed by default**; `AddEventStoreCommandStatusLocation(Uri)` opts into absolute mode (rejects non-absolute / non-http(s) / userinfo-bearing URIs with a support-safe `ArgumentException`). Real internal builder unit-tested in `Client.Tests` (has `InternalsVisibleTo`).
- ✅ **AC2/AC3 — absolute-when-configured / fail-closed-when-not.** Generated 202 emits `Location: {gatewayStatusBase}/api/v1/commands/status/{statusKey}` at request time via the injected builder; no header when unconfigured. The relative `"/api/v1/commands/status/"` literal is removed from the emitter — the generated call passes the **raw** `__hexalithResponse.CorrelationId` (single reference; no `CorrelationId == MessageId` assumption). `Uri.EscapeDataString` moved into the builder.
- ✅ **AC4 — failure path unchanged.** `MapGatewayException` untouched (no `Location`, own `Retry-After`).
- ✅ **AC5 — no CS9113 regression.** `ICommandStatusLocationBuilder` primary-ctor parameter is emitted **only when the controller has ≥1 command action**; query-only controllers keep the single-arg ctor. Explicit `Run_QueryOnlyController_OmitsCommandStatusLocationBuilderConstructorParameter` test guards the build break.
- ✅ **AC6 — tests replaced, all call sites updated.** Relative-string assertions replaced by policy assertions (absolute-when-configured, absent-when-unconfigured, never-relative `ShouldNotStartWith("/")`). All generated-controller construction sites updated for the new DI surface — source-string literal + both `Activator.CreateInstance` reflection sites (each using a **local public-interface fake**, never the internal impl, since those projects have no `InternalsVisibleTo`).
- ✅ **AC7 — Sample host demonstrates both states.** `Sample.Api` wires `AddEventStoreCommandStatusLocation` from optional config `EventStore:GatewayStatusBase`, defaulting fail-closed; `SampleApiGeneratedControllerRuntimeTests` proves absolute-when-configured and no-`Location`-when-unconfigured against the real compiled `CounterRestController`.
- ✅ **AC8 — ledger closed + green gates.** `deferred-work.md` spec-2-2 and spec-2-3 command-status `Location` entries flipped to `RESOLVED 2026-07-07 by Story 2.6`. Release build clean; all three configured focused suites green.

**Additional correctness hardening (defense-in-depth, matching the codebase's existing pattern):** added `statusLocationBuilder` and `__hexalithStatusLocation` to `RestApiControllerEmitter.ReservedActionIdentifiers` — the sibling ctor param `gateway` and every generated `__hexalith*` local were already reserved so a user route/query parameter sanitized to that name emits a friendly `RestApiDuplicateParameter` diagnostic instead of uncompilable generated code.

**Coordination note:** Story **2.7** (AD-18, outbound DAPR routing-header ownership) is a `ready-for-dev` sibling that also edits `EventStoreServiceCollectionExtensions.cs`, `Sample.Api/Program.cs`, and `Sample.Tests`. This story's edits are additive and non-conflicting; the existing `DaprAppIdHandler` wiring in `Sample.Api/Program.cs` was left intact (2.7 owns its removal).

### File List

**Production (new):**
- `src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationOptions.cs`
- `src/Hexalith.EventStore.Client/Gateway/ICommandStatusLocationBuilder.cs`
- `src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationBuilder.cs`

**Production (modified):**
- `src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs` — fail-closed `TryAddSingleton` default in `AddEventStoreGatewayClient`; new `AddEventStoreCommandStatusLocation(Uri)`; `using Microsoft.Extensions.DependencyInjection.Extensions;`.
- `src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs` — conditional `ICommandStatusLocationBuilder` ctor param (command-action gate); replaced relative `Location` literal with `statusLocationBuilder.TryBuild(...)`; reserved `statusLocationBuilder` + `__hexalithStatusLocation`.
- `samples/Hexalith.EventStore.Sample.Api/Program.cs` — optional `EventStore:GatewayStatusBase` → `AddEventStoreCommandStatusLocation`; default fail-closed.

**Tests (new):**
- `tests/Hexalith.EventStore.Client.Tests/Gateway/CommandStatusLocationBuilderTests.cs`

**Tests (modified):**
- `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiControllerGenerationTests.cs` — ctor literal; policy Location assertions (happy-path + referenced-command); new query-only CS9113 guard.
- `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.cs` — `CreateController` DI surface; split configured/unconfigured 202 tests; local public-interface fake.
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGeneratedControllerRuntimeTests.cs` — `CreateController` DI surface; configured (absolute) + fail-closed Location proofs; local public-interface fake.
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiStructuralTests.cs` — mechanical ctor-parameter assertion update (2-arg: `IEventStoreGatewayClient` + `ICommandStatusLocationBuilder`).

**Artifacts (modified):**
- `_bmad-output/implementation-artifacts/deferred-work.md` — spec-2-2 & spec-2-3 command-status Location entries flipped to `RESOLVED 2026-07-07 by Story 2.6`. *(This story enforces rest-generator-hardening backlog item **S2**; S1/S3/S4/S5/S6 remain open under their action item — backlog file not modified.)*
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml` — story status `ready-for-dev` → `in-progress` → `review`.

### Change Log

- 2026-07-07: Implemented AD-17 generated command-status Location policy (Story 2.6). Added Client `ICommandStatusLocationBuilder`/`CommandStatusLocationOptions` seam (fail-closed default + `AddEventStoreCommandStatusLocation`); changed `RestApiControllerEmitter` to resolve an absolute `Location` at request time (conditional ctor param, no relative literal); replaced generator-output + runtime tests with configured/unconfigured/never-relative policy assertions; wired Sample host; closed spec-2-2/spec-2-3 deferred entries. Absorbs rest-generator-hardening S2. Gates green: Release build 0/0; Client.Tests 527, RestApi.Generators.Tests 110, Sample.Tests 116.

## Review Findings

_Senior code review (bmad-code-review, 3-layer adversarial: Blind Hunter · Edge Case Hunter · Acceptance Auditor), 2026-07-08. Diff baseline `1f3ae822`..`87ac4450`. Acceptance Auditor confirmed all 8 ACs satisfied and cleared the CA2007/Server.Tests concern. 4 findings survived triage (1 decision, 3 patch); 5 dismissed as noise/by-design._

**Decision-needed**

- [x] [Review][Decision] **Accepted as-is (kept strict throw) — 2026-07-08.** Blank/whitespace `CorrelationId` fails open (500) instead of fail-closed [src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationBuilder.cs:15] — Resolution: keep the spec-mandated, test-asserted throw; the path is unreachable in the integrated system (gateway defaults `CorrelationId` to the always-present ULID `MessageId`), so no code/spec/test change. The generated command action calls `statusLocationBuilder.TryBuild(__hexalithResponse.CorrelationId, …)` inside `try { … } catch (EventStoreGatewayException ex)` (`RestApiControllerEmitter.cs:281`, catch at `:287`). A blank/whitespace key makes `ArgumentException.ThrowIfNullOrWhiteSpace` throw an `ArgumentException` — not an `EventStoreGatewayException` — so it escapes the catch → HTTP 500 *after the command was already submitted*: the one spot where the component's fail-closed thesis inverts to fail-open. **Tension:** the throw is spec-mandated (Task 1) and test-asserted (`CommandStatusLocationBuilderTests.TryBuild_WithBlankStatusKey_Throws`), and reachability is ~nil (the platform gateway defaults `CorrelationId` to the always-present ULID `MessageId`). Options — (a) **Keep** the strict throw: a blank key is an upstream contract violation that should surface loudly (accept/dismiss); (b) **Harden to fail-closed**: builder returns `false` (no `Location`, still `202`) on a blank key, updating the spec + the `_Throws` test accordingly. (blind+edge)

**Patch**

- [x] [Review][Patch] **Applied 2026-07-08.** Base-URI robustness — query/fragment base composes a broken 404 `Location`; relative/invalid base via direct `Configure` throws at request time (500) [src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:65; src/Hexalith.EventStore.Client/Gateway/CommandStatusLocationBuilder.cs:23] — (a) `AddEventStoreCommandStatusLocation` rejects only non-absolute / non-http(s) / userinfo; a base carrying a query or fragment (e.g. `https://gw.example/?x=1`) passes, and the builder's `AbsoluteUri.TrimEnd('/') + "/api/v1/commands/status/" + key` swallows the path into the query/fragment → client polls a 404 (defeats AD-17's whole purpose). (b) The builder null-checks the base then calls `.AbsoluteUri` unconditionally; a relative/invalid `Uri` set directly via `services.Configure<CommandStatusLocationOptions>` (bypassing the validating helper) throws `InvalidOperationException` at request time → 500 (fail-open). Fix: validator also rejects non-empty `Query`/`Fragment` (keep a path prefix — it composes correctly for proxy-hosted gateways); builder guards `!gatewayStatusBase.IsAbsoluteUri` → fail-closed (`location = null; return false`). (blind+edge)

- [x] [Review][Patch] **Applied 2026-07-08.** New published public surface has no tests — `AddEventStoreCommandStatusLocation` validation branches + fail-closed DI default unexercised [src/Hexalith.EventStore.Client/Registration/EventStoreServiceCollectionExtensions.cs:59] — `Hexalith.EventStore.Client` ships as a NuGet package; the extension's three throw conditions and the "always resolvable, fail-closed by default" DI guarantee (`AddEventStoreGatewayClient` `TryAddSingleton`) have zero coverage — a refactor that drops the `TryAddSingleton` or inverts a validation predicate stays green. Fix: add `Client.Tests` cases asserting (i) each `AddEventStoreCommandStatusLocation` rejection (non-absolute, non-http(s), userinfo) throws `ArgumentException`; (ii) after `AddEventStoreGatewayClient`, `BuildServiceProvider().GetRequiredService<ICommandStatusLocationBuilder>().TryBuild(...)` resolves and fails closed. (blind)

- [x] [Review][Patch] **Applied 2026-07-08.** Sample host config gate disagrees with the extension validator → userinfo/malformed value crashes startup instead of failing closed [samples/Hexalith.EventStore.Sample.Api/Program.cs:82] — The inline guard checks absolute + http/https but not userinfo (nor query/fragment); a value like `https://<username>:<password>@gw.example` passes it, reaches `AddEventStoreCommandStatusLocation`, which throws → unhandled at `builder.Build()`/startup, contradicting the adjacent comment "When the value is absent or malformed the … fail-closed default applies." Fix: mirror the extension's checks in the gate (skip → fail-closed), or wrap the call in try/catch and fall back to the fail-closed default. (blind+edge+auditor)

**Dismissed (5):** query-only reserved-name "false positive" — the reserved list is intentionally global (already mixes command-only `__hexalithRequest`/`__hexalithResponse` with query-only `ifNoneMatch`; new entries follow the same conservative pattern); double `AddEventStoreCommandStatusLocation` last-wins — standard additive `IServiceCollection.Configure` semantics; unbounded `Location` length — value = bounded config base + fixed path + ULID key; `AbsoluteUri` host/port/IDN normalization — standard and correct for a browser-facing origin; builder-vs-platform escaping asymmetry — identical for ULIDs, the only key type.

**Housekeeping (not a diff finding):** the Acceptance Auditor found the CLAUDE.md "known pre-existing build failure: `Server.Tests` does not build (CA2007)" note is likely **stale** — `tests/Directory.Build.props:10` `NoWarn`s `CA2007` for all test projects (the full-solution Release build below is clean with `Server.Tests` included). Worth reconciling separately.

**Review resolution — 2026-07-08.** Decision accepted as-is (kept strict throw). All 3 patch findings applied:
- Base-URI robustness — `AddEventStoreCommandStatusLocation` now also rejects a base with a query or fragment (`EventStoreServiceCollectionExtensions.cs`); `CommandStatusLocationBuilder.TryBuild` now fails closed on a non-absolute base instead of throwing `.AbsoluteUri` at request time.
- Test coverage — added `ServiceCollectionExtensionsTests` cases: fail-closed DI default resolves via `AddEventStoreGatewayClient`; configured base resolves an absolute builder; `AddEventStoreCommandStatusLocation` rejects non-origin (ftp / userinfo / query / fragment), relative, and null-services inputs (+8 tests).
- Sample host — `Sample.Api/Program.cs` config gate now mirrors the extension's userinfo/query/fragment checks so a malformed value is skipped (fail-closed) rather than crashing startup.

Gates re-run green: `dotnet build Hexalith.EventStore.slnx -c Release` → **0 Warning(s), 0 Error(s)**; `Client.Tests` **535/535** (was 527); `Sample.Tests` **116/116**; `RestApi.Generators.Tests` **110/110**.


## Migrated epic acceptance criteria

**Given** Tenants UI issues commands and queries
**When** its source/package dependency graphs, compiled controllers, and runtime endpoint inventory are inspected independently
**Then** it uses Tenants/EventStore typed client libraries and exposes no generated or hand-written per-message API controller or endpoint
**And** REST generator, external API host, and domain-service implementation dependencies remain absent in both modes.

**Given** a deterministic typed-client fixture supplies `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, `LocalOnly`, or `Unknown`
**When** tenant detail, list, membership, global-administrator, audit, or empty collection surfaces render
**Then** lifecycle is shown as a distinct localized, support-safe, non-colour-only indicator while threshold freshness remains separately visible
**And** the fixture is not presented as proof of real gateway provenance or persisted read-model classification.

**Given** lifecycle evidence changes while a high-impact flow is open
**When** member, configuration, metadata, tenant-lifecycle, or global-administrator mutation availability is recomputed
**Then** only projection-confirmed `Current` remains enabled and every other lifecycle fails closed immediately
**And** denial preserves the user's context and explains the evidence state without exposing transport internals.

**Given** lifecycle status changes on a page or collection surface
**When** assistive technology observes the update
**Then** the surface-level status region announces the transition once, row badges remain non-live, and focus is not moved unexpectedly
**And** empty collections still expose the snapshot lifecycle state.

**Given** English and French resources are compared
**When** canonical lifecycle, denial, loading, and support-safe messages are validated
**Then** key sets remain in parity and operational language follows the approved UX vocabulary
**And** implementation does not redefine the design system or depend on color alone.

**Given** focused UX acceptance is requested
**When** Sally and the Tenants maintainer review the evidence
**Then** the artifact records the exact Tenants SHA, accepted surfaces, test inventory, resource parity, limitations, and approval source
**And** production gateway classification evidence is cited to Story 2.11 rather than double-owned here.

**Given** Story 2.6 validation runs
**When** source- and package-mode composition, gateway-fixture, component render, mutation-gate, route guard, localization, Server, and integration fallback lanes execute
**Then** focused and full UI evidence passes under warnings-as-errors and intentionally uninitialized nested submodules remain untouched.

## Prior builds


### 2-6-tenants-ui-client-library-alignment-and-ux-evidence.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md

# Story 2.6: Tenants UI Client-Library Alignment And UX Evidence

Status: done

The parent Story 2.4 spec records UI-boundary guardrails. This child reviews typed-client
consumption, absence of generated/hand-written per-message controllers, and canonical UX
presentation of already-classified states. Story 2.11 exclusively owns provenance validation,
lifecycle classification, and gateway consumer proof; this story cites that evidence without
signing it off. `done` requires Sally's focused UX review, Tenants maintainer approval, the exact
Tenants SHA, and structural/UI test evidence.

## Acceptance Evidence

The direct admin-authored approval model used by Stories 2.4 and 2.5 is accepted for the published
baseline `11d69920526f9881ad8c2216b28e82e497543c67`:

- `gh api repos/Hexalith/Hexalith.Tenants/collaborators/jpiquot/permission --jq .permission` -> `admin`.
- `git -C references/Hexalith.Tenants show -s --format='%H%n%an <%ae>%n%cn <%ce>%n%s' 11d69920526f9881ad8c2216b28e82e497543c67` -> Jérôme Piquot (`jpiquot@itaneo.com`) is both author and committer.
- `git ls-tree HEAD references/Hexalith.Tenants` -> gitlink `11d69920526f9881ad8c2216b28e82e497543c67`.
- `git -C references/Hexalith.Tenants rev-parse origin/main` -> `11d69920526f9881ad8c2216b28e82e497543c67`.

The later final-acceptance record below pins the approved presentation baseline at Tenants
`55e6000a41e7846868ff7512b79e5f7a36464a37`. The fourth-pass owner decisions are applied and
verified in the current Tenants working tree at base `fc9a5d86436f95ace77930c0ec522fe2b3afdb45`;
they remain uncommitted because this review did not authorize a commit.

### Review Findings

#### 2026-07-29 Code Review — fourth pass (`11d6992..55e6000`)

- [x] [Review][Patch] [high] **Fixed 2026-07-30 after owner scope expansion.** Every affected high-impact mutation flow now requires `ProjectionLifecycleState.Current`; member and global-administrator gates remain fail-closed, while configuration set/remove, metadata edit, and lifecycle availability now reject `Unknown` and every other non-current lifecycle. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Configuration/TenantConfigurationManagement.razor]
- [x] [Review][Patch] [medium] **Fixed 2026-07-30 after owner decision.** Freshness and projection lifecycle render as separate localized indicators, including independent configuration-state copy. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Shared/ProjectionLifecycleBadge.razor]
- [x] [Review][Patch] [medium] **Fixed 2026-07-30 after owner decision.** Snapshot/surface-level status regions announce lifecycle transitions once; row badges remain non-live. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Shared/ProjectionLifecycleStatus.razor]
- [x] [Review][Patch] [medium] **Fixed 2026-07-30 after owner decision.** A projection-backed `304` with absent or `Unknown` lifecycle now resolves to `Unknown` instead of inheriting retained lifecycle; regression coverage and Story 2.11 rationale are reconciled. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs]
- [x] [Review][Patch] [high] **Fixed 2026-07-30.** Authoritative `Stale` lifecycle has its own badge and can no longer fall through to legacy `Current` freshness. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Shared/ProjectionLifecycleBadge.razor]
- [x] [Review][Patch] [high] **Fixed 2026-07-30.** An open lifecycle command recomputes availability whenever parent evidence changes, disabling the flow immediately when lifecycle or authorization becomes unsafe. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Lifecycle/TenantLifecycleActionAvailability.razor]
- [x] [Review][Patch] [high] **Fixed 2026-07-30.** The forbidden endpoint guard recognizes dotted numeric and constrained API-version route segments, with direct regression theories. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs]
- [x] [Review][Patch] [high] **Fixed 2026-07-30.** Collection surfaces render snapshot lifecycle evidence even when there are no rows. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Pages/TenantsWorkspace.razor]
- [x] [Review][Patch] [medium] **Fixed 2026-07-30.** Tenant-detail composition and reauthorization failures preserve lifecycle evidence already resolved by the gateway. [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs]
- [x] [Review][Patch] [medium] **Fixed 2026-07-30.** Debug/source and Release/package dependency checks use isolated intermediate paths and assets files. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs]
- [x] [Review][Patch] [medium] **Fixed 2026-07-30.** Consumer render tests prove separate lifecycle/freshness evidence on real pages, grids, and empty collection surfaces. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/TenantListSurfaceTests.cs]

#### 2026-07-26 Code Review — third pass

- [x] [Review][Patch] [high] **Fixed 2026-07-27.** Added `ProjectionLifecycleState` alongside freshness on UI snapshots/rows, threaded it through all five gateway/UI surfaces, rendered `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly` as distinct localized badge states, and blocked lifecycle actions whenever authoritative lifecycle is non-current. The threshold-only freshness enum remains unchanged. [_bmad-output/initiative-eventstore/archive-v6/epics.md:1326]
- [x] [Review][Patch] [high] **Fixed 2026-07-27.** Replaced the ratified-overlap record with an exclusive Story 2.11 ownership citation; gateway classification and its tests are now listed only as 2.11-owned evidence, while 2.6 owns presentation and host alignment. [_bmad-output/initiative-eventstore/archive-v6/epics.md:1321]
- [x] [Review][Patch] [high] **Fixed 2026-07-27.** Added the reproducible admin/author/committer/gitlink/`origin/main` authority chain above and marked Sally's `11d6992` artifact as historical for its narrowed scope. The post-patch final-SHA and human approvals remain open. [_bmad-output/implementation-artifacts/evidence/story-2-6/ux-review-sally-2026-07-26.md]
- [x] [Review][Patch] [medium] **Fixed 2026-07-27.** The AC1 guard now restores and inspects NuGet's resolved transitive project/package library closure independently in Debug/source and Release/package modes; compiled binding and REST opt-in checks remain complementary. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs]
- [x] [Review][Patch] [medium] **Fixed 2026-07-27.** Added 200-path lifecycle-precedence theories with visible kind, freshness, lifecycle, and row assertions for memberships, global administrators, audit, and tenant list. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs]
- [x] [Review][Patch] [medium] **Fixed 2026-07-27.** Expanded all four retained-snapshot 304 matrices with null metadata and explicit stale/lifecycle evidence from untrusted provenance, asserting lifecycle, row state, surface kind, and reason. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs]
- [x] [Review][Patch] [medium] **Fixed 2026-07-27.** The compiled-controller guard now uses MVC's `ApplicationPartManager` and `ControllerFeatureProvider`, covering POCO `[Controller]` discovery. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs]
- [x] [Review][Patch] [medium] **Fixed 2026-07-27.** Timeout cleanup now kills the process tree, awaits exit, and drains both redirected readers before reporting the timeout. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs]
- [x] [Review][Patch] [low] **Fixed 2026-07-27.** Tenant-management route detection is segment-based and accepts arbitrary prefixes plus numeric API-version segments; direct theories pin the versioned/dynamic forms. [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs]
- [x] [Review][Patch] [low] **Fixed 2026-07-27.** The current validation record below uses exact workspace-relative commands with no ellipses. [_bmad-output/initiative-eventstore/archive-v6/implementation/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md]

- [x] [Review][Patch] Reject non-projection-backed lifecycle evidence before mapping UI freshness [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:792]
- [x] [Review][Patch] Evaluate the effective UI dependency graph instead of raw project `Include` text [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:166]
- [x] [Review][Patch] Verify compiled UI controllers and runtime endpoints instead of literal source markers [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:186]

#### 2026-07-15 Review Resolution

- Patched UI freshness mapping so only projection-backed provenance can produce current or stale lifecycle evidence; handler-computed, missing, and invalid provenance remain unknown.
- Replaced raw project/source scans with evaluated source/package dependency checks, compiled-controller inspection, and an in-process endpoint inventory.
- Validation: Release package-mode build passed with zero warnings/errors; focused query-gateway tests passed 103/103; composition/runtime-boundary tests passed 16/16; the full UI test assembly passed 881/881; Debug source-mode build passed with the unrelated Memories source edge pinned to package mode.
- Remaining completion gates: Sally's focused UX review, Tenants maintainer approval, and an exact committed Tenants SHA are not yet recorded. The story therefore remains `in-progress`.

#### 2026-07-26 Code Review (commits `56c506c^..8ab537e`)

Adversarial review of the four File List paths across four layers (blind-hunter, edge-case-hunter,
verification-gap, acceptance-auditor). Line references are current-state at Tenants HEAD `42f0c5c`;
the reviewed range ended at `8ab537e` and later commits have moved these files.

- [x] [Review][Decision] Story 2.11 ownership encroachment — **The 2026-07-26 overlap decision was superseded on 2026-07-27:** the owner retained Story 2.11's exclusive epic boundary; see "Story 2.11 Exclusive Ownership Citation" below. The entire production change (provenance gate, lifecycle-precedes-`IsStale` selection, fail-closed `Unknown`, and the four call-site rewrites) plus ten new theories implement and prove behaviour `planning-artifacts/epics.md:72` assigns **exclusively** to Story 2.11, which is itself still in `review`. AC2 requires 2.6 to *cite* 2.11 "rather than re-proving or signing off those behaviors"; the story file never mentions 2.11 and instead restates the contract as its own rule (lines 16-17), then signs off on it (line 46). Corroborates readiness finding MAJ-2 (2.6/2.11 double-own the Tenants-UI provenance AC). Decide: re-scope 2.6, move this evidence to 2.11, or ratify the overlap.
- [x] [Review][Decision] AC3 unmet on all three gates, and the story file is factually false about the SHA — **Resolved 2026-07-26: owner chose "seek approval, record SHA".** The false claim is corrected in the Completion Notes with the actual commits (`56c506c`, `8ab537e`) and review-time Tenants SHA `42f0c5c`; maintainer approval and Sally's UX review remain open gates. **No submodule file is to be edited until approval is confirmed — this blocks all 11 patch findings below, which are every one of them edits under `references/Hexalith.Tenants`.** Original finding: line 47 stated the four Tenants changes are "uncommitted on base SHA `28630b94`"; `git merge-base --is-ancestor 8ab537e HEAD` succeeds, so they are committed as `56c506c`/`8ab537e` and are on Tenants `main`. No Sally UX review, no Tenants maintainer approval, and no exact approved SHA — while `project-context.md:75` forbids modifying submodule files without explicit approval. Every patch below is also a submodule edit under the same gate. Decide: obtain approval and record the SHA, or revert.
- [x] [Review][Decision] AC2's 2.6-owned half is not implemented, and the diff makes four of AC3's seven states unrepresentable — **The 2026-07-26 deferral was superseded on 2026-07-27:** the owner kept AC3 unchanged and selected the additive lifecycle representation implemented by the third-pass patch. Original finding: no `.razor`, bUnit render, or resource file is touched; all new tests are gateway-level. `ReadModelFreshnessState` carries only `{Unknown, Current, Aging, Stale}`, so the new mapping collapses `Rebuilding`/`Degraded`/`Unavailable`/`LocalOnly` into `Unknown` and the new theories pin that collapse as intended. AC3 requires canonical support-safe treatment for rebuilding/degraded/unavailable/local-only. Decide whether a representable lifecycle state model (platform change) is a prerequisite before any UX work can be reviewed.
- [x] [Review][Dismissed 2026-07-26] A 304 carrying lifecycle-only evidence discards a previously-`Stale` snapshot and renders `Ready` — **verified as intended behaviour, not a defect.** The ETag matched, so the retained rows are valid, and an authoritative `ProjectionBacked` lifecycle of `Current` should clear a stale claim. This is exactly what the lifecycle clause this story added was for [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1163]
- [x] [Review][Patch → Routed] `ResolveFreshness` = `Current` gates mutations that `ProjectionLifecyclePolicy.CanMutate` denies — **mechanism proven 2026-07-26; closed here by routing, not by patching.** The defect is recorded as a HIGH entry in `deferred-work.md` under "routed to Story 2.11" and is listed in `2-11-query-provenance-consumption-in-generated-rest-and-tenants.md` as a blocker that must be resolved before Story 2.11 leaves `review`. Handoff verified 2026-07-26; nothing further is actionable inside Story 2.6's scope. See the proof below [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantAudit/TenantCorrectionStartIntent.cs:88]

  **Proof.** `ProjectionLifecyclePolicy.CanMutate` (`src/Hexalith.EventStore.Contracts/Queries/ProjectionLifecyclePolicy.cs:83`)
  requires `provenance == ProjectionBacked && lifecycle == Current`. `ResolveFreshness`
  (`TenantQueryGateway.cs:1141-1161`) returns `Current` on **two** distinct paths: the authoritative
  `Lifecycle == Current` branch, and the legacy fall-through where `Lifecycle == Unknown` and
  `IsStale == false`. On that second path `Freshness == Current` while `CanMutate` returns `false`. The
  correction surface gates only on `context.Row.Freshness is not ReadModelFreshnessState.Current`, so a
  producer that emits no lifecycle header but sets legacy `IsStale: false` — the exact shape
  `QueriesController.cs:136-139` produces when `Lifecycle == Unknown` — enables a tenant correction that
  platform policy denies. This is a fail-open in the mutation gate.

  **Why it is not patched here.** At review time `TenantAuditRow` carried only `Freshness`; the 2026-07-27
  presentation patch now transports `Lifecycle`, but `TenantCorrectionStartIntent` still gates on freshness
  alone. Changing that mutation policy is exclusively Story 2.11-owned and remains a blocker before 2.11
  leaves `review`.
- [x] [Review][Patch] **Fixed 2026-07-26.** Lifecycle-on-304 and lifecycle-over-`IsStale` precedence are verified on the tenant-detail surface only; four of five surfaces sharing the changed helper are unexercised [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:2129]
- [x] [Review][Patch] **Fixed 2026-07-26.** The two new fail-closed 304 branches have no coverage; the same commit rewrote every 304 fixture to hardcode `ProjectionBacked` [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:2043]
- [x] [Review][Defer] `ResolveDetailKindForFreshness` is dead code — **attribution corrected 2026-07-26: not caused by Story 2.6.** `git log -S` places the caller removal in Tenants `b73093b` (tenant configuration read policy), which post-dates `8ab537e`; this story's production diff never mentions the symbol. Deferred to the owning story [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1175]
- [x] [Review][Patch] **Fixed 2026-07-26** (3-minute timeout + `Kill(entireProcessTree: true)`, `-nodeReuse:false`, guarded `JsonDocument.Parse`, `TryGetProperty("Items")`, and a diagnostic `Win32Exception` wrap). `ReadEvaluatedDependencyValuesAsync` is environmentally fragile — no timeout or cancellation, no `-nodeReuse:false`, unguarded `JsonDocument.Parse`/`GetProperty("Items")`, bare `Win32Exception` when `dotnet` is off `PATH` [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:500]
- [x] [Review][Patch] **Fixed 2026-07-26.** The `Analyzer`/`Reference` item types in the `-getItem` request are vacuous, giving the AC1 analyzer assertion false authority [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:515]
- [x] [Review][Patch] **Fixed 2026-07-26.** `MatchesDependencyIdentity` false-positive landmine via MSBuild's `Filename` metadatum [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:549]
- [x] [Review][Patch] **Fixed 2026-07-26.** `TenantsUiHost_DoesNotExposeTenantManagementApiEndpoints` is a bare negative assertion over a reduced host, with no positive control [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:224]
- [x] [Review][Patch] **Fixed 2026-07-26.** Unioning both evaluation modes weakens the one positive dependency assertion [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:194]
- [x] [Review][Patch] **Fixed 2026-07-26.** `Get_tenant_projection_lifecycle_precedes_legacy_stale_evidence` asserts freshness but never surface kind [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:111]
- [x] [Review][Defer] A 304 carrying `Lifecycle: Degraded` renders `Ready` while the identical 200 renders `Degraded` [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1169] — deferred, pre-existing
- [x] [Review][Defer] `IsTenantManagementApiRoute` hardcodes route prefixes with no shared constant [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:559] — deferred, pre-existing
- [x] [Review][Defer] Marker enforcement for the UI host now runs only in the EventStore repo's suite [tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs:119] — deferred, pre-existing
- [x] [Review][Defer] Tier placement — a full Blazor host boot and two MSBuild subprocesses run in the Tier-1 unit list [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:224] — deferred, pre-existing

#### Story 2.11 Exclusive Ownership Citation (owner decision, 2026-07-27)

The authoritative AC2 boundary in `planning-artifacts/epics.md:72` is retained. Story 2.11
(`2-11-query-provenance-consumption-in-generated-rest-and-tenants`) exclusively owns provenance
preservation, authoritative lifecycle/header classification, fail-closed `Unknown` behavior, gateway
consumer implementation, and its persisted/real-gateway evidence. The 2026-07-26 overlap decision is
superseded; Story 2.6 cites that work and does not sign it off.

Story 2.6 owns only the typed-client/UI-host boundary and canonical accessible presentation of the
already-classified `ProjectionLifecycleState` alongside the independent freshness threshold. Physical
gateway plumbing needed to transport that state remains 2.11-owned even when it feeds 2.6-owned
components. Review findings against gateway classification and 304 handling are recorded in Story 2.11;
presentation findings and bUnit evidence remain here.

#### 2026-07-26 Code Review — second pass (current state at Tenants `42f0c5c`)

Four adversarial layers (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor) over the
**current content** of the four File List files, not the incremental `56c506c^..8ab537e` range. 61 raw
findings triaged. The submodule-approval gate that blocked the first pass is cleared as of this review.

**Historical scope boundary established by this pass.** Before the 2026-07-27 presentation patch,
Story 2.6's entire production change was 29 lines: the
provenance gate plus lifecycle-precedence in `ResolveFreshness` / `ResolveNotModifiedFreshness`, and four
`result.Metadata?.IsStale == true` → `freshness is ReadModelFreshnessState.Stale` call-site rewrites.
Everything else in these 4,329 lines arrived from later stories (support-safe copy, tenant configuration,
cursor paging, Memories search). Findings are routed on that boundary.

- [x] [Review][Decision] The AC1 structural test cannot see transitively acquired dependencies — **Resolved 2026-07-26: owner chose "strengthen the technique."** The fix is to inspect the compiled UI assembly's referenced-assembly closure (and generated-source output) rather than the MSBuild evaluation, so a REST generator arriving through `Hexalith.Tenants.Client` becomes visible. This resolution absorbs the `Analyzer`/`Reference` vacuity patch and the union/empty-set patch below. **Correction to the original finding:** the review first reported the `Hexalith.Tenants.Client` reference as inert because no UI source has a `using` for it. That framing is wrong. `Hexalith.Tenants.Client.csproj` is the *sole* supply path for both `Hexalith.Tenants.Contracts` and `Hexalith.EventStore.Client` into the UI — the UI declares neither directly (`Hexalith.Tenants.UI.csproj` contains zero references to either), and `TenantQueryGateway.cs:4-11` imports both. Deleting that one reference breaks the build, so the positive assertion is load-bearing and AC1's "uses Tenants/EventStore client libraries" is honestly satisfied. The real defect is confined to the three **negative** assertions: `-getItem` is evaluation-time and reads only the project's own declared items, so anything `Hexalith.Tenants.Client` pulls in is invisible to all three. Measured control: on `Hexalith.Tenants.Api`, which does carry the generator, it appears only under `ProjectReference`; `Analyzer` returns the same four SDK built-ins for both projects and `Reference` returns zero [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:198]
- [x] [Review][Patch] The 304 provenance gate and lifecycle clause this story added have zero test coverage on all four consuming surfaces [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1163]
- [x] [Review][Patch] `Get_tenant_not_modified_applies_authoritative_lifecycle_evidence` is tautological — the detail path discards the 304 wholesale, and both fixtures carry identical metadata [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:184]
- [x] [Review][Patch] Recorded validation evidence (103/103, 16/16) predates half this story's own implementation; current state is 140/140 and 23/23 [_bmad-output/initiative-eventstore/archive-v6/implementation/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md:90]
- [x] [Review][Patch] The `Analyzer` and `Reference` item types in the `-getItem` request carry no signal, so the REST-generator assertion cannot see a transitively acquired generator [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:515]
- [x] [Review][Patch] The dependency test passes vacuously on an empty item set, and its one positive assertion runs over the union of both evaluation modes [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:194]
- [x] [Review][Patch] `TenantsUiHost_DoesNotExposeTenantManagementApiEndpoints` has no positive control, and its `ControllerActionDescriptor` clause is unsatisfiable because the host never calls `AddControllers()` [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:224]
- [x] [Review][Patch] `ReadEvaluatedDependencyValuesAsync` has no timeout or cancellation on the MSBuild subprocess [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:500]
- [x] [Review][Patch] AC2's 2.6-owned half has no cited evidence — the Completion Note certifies only the 2.11-owned provenance behaviour [_bmad-output/initiative-eventstore/archive-v6/implementation/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md:99]
- [x] [Review][Patch] `MatchesDependencyIdentity` false-positive via MSBuild's `Filename` metadatum, confirmed by measurement [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:549]
- [x] [Review][Patch] The tenant-list surface has no provenance-gate theory while the other four surfaces each have one [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:90]
- [x] [Review][Patch] AC1's "no assembly opt-in" clause has no proof anywhere in the Tenants suite [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs:170]
- [x] [Review][Patch] `sprint-status.yaml` still routes AD-17 command-status `Location` enforcement to "Story 2.6" after the renumber moved it to Story 2.9 [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:271]
- [x] [Review][Defer] `EnrichRowsAsync`/`LoadTenantDetailAsync` publish member/owner counts with none of the guards the search path applies — no tenant-identity check, no `Members` null guard, no `IsDegraded` check [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1009] — deferred, pre-existing
- [x] [Review][Defer] A single row's detail failure outside `{403,404,503}` destroys the whole fetched tenant list [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1024] — deferred, pre-existing
- [x] [Review][Defer] Non-`EventStoreGatewayException` failures escape four of the six public read methods [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:283] — deferred, pre-existing
- [x] [Review][Defer] 304 evidence asymmetries: zero-evidence 304 re-affirms the previous claim and `Degraded` is sticky across 304s; **the per-row freshness contradiction was fixed 2026-07-27** [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs] — deferred, pre-existing residuals
- [x] [Review][Defer] `ResolveTenantListKindForFreshness` lacks the surface-kind whitelist its three siblings have, promoting `Error`/`Unauthorized` to `Empty` [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:1267] — deferred, pre-existing
- [x] [Review][Defer] `ReadModelFreshnessState.Aging` is absent from the mutation-blocking set, a latent fail-open for the deferred read-model-age work [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantDetail/TenantLifecycleAvailability.cs:42] — deferred, pre-existing
- [x] [Review][Defer] A search term containing a control character silently becomes an unfiltered full list with no notice [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:550] — deferred, pre-existing
- [x] [Review][Defer] `payload.Items == null` throws `NullReferenceException` on three surfaces with no generic exception handler [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:244] — deferred, pre-existing
- [x] [Review][Defer] Test-quality cluster: fixture queue-underflow keeps two tests green, `ContentSnippet` safety claim is asserted nowhere, `TenantDetailSnapshot.ErrorMessage` has zero consumers, French resource strings lack accents, and two tests couple CI to documentation prose [references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs:501] — deferred, pre-existing

**Attribution correction.** The open finding above at line 46 states `ResolveDetailKindForFreshness` became
dead "after the detail 304 path was rewritten". That rewrite was **not** Story 2.6: `git log -S` shows the
caller was removed in Tenants `b73093b` ("implement tenant configuration read policy and management
context"), which post-dates `8ab537e`. Story 2.6's production diff does not mention the symbol at all. The
dead code is real but belongs to the tenant-configuration story.

**Dismissed after verification (6).** Notably the open finding at line 42 — "a 304 carrying lifecycle-only
evidence discards a previously-`Stale` snapshot and renders `Ready`" — is the *intended* behaviour of the
change this story made: the ETag matched, so the retained rows are valid, and an authoritative
`ProjectionBacked` lifecycle of `Current` should clear a stale claim. Also dismissed: the theory that the
four call-site rewrites fail open when provenance is not projection-backed. Verified they do not —
`HandlerComputed` + `IsStale: true` now yields `Ready(composition, eTag, freshness)` carrying
`Freshness = Unknown`, and `TenantLifecycleAvailability.Evaluate` blocks mutations on `Unknown`, so the
mutation gate stays fail-closed while the badge stops over-claiming `Stale` on non-projection evidence.

## Dev Agent Record

### Debug Log References

**Superseded 2026-07-15 run** (state at Tenants `56c506c`, i.e. BEFORE this story's second implementation
commit `8ab537e` added the AC2 lifecycle theories — see the correction below):

- `dotnet build … --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false` -> **Build succeeded. 0 warnings, 0 errors.**
- `… -class …TenantQueryGatewayTests` -> **103/103 passed.**
- `… -class …TenantsUiCompositionTests` -> **16/16 passed.**
- `… (full assembly)` -> **881/881 passed.**
- Root and Tenants `git diff --check` -> **passed.**

**Current run 2026-07-26** (Tenants `42f0c5c` plus the second-pass review patches). Note the added
`-p:HexalithCommonsFromSource=false`: without it the source-built `Hexalith.Commons.UniqueIds` 3.82.0
collides with the cached 2.28.2 package and the build fails with `CS1704`.

- `dotnet build /…/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-restore -nodeReuse:false` -> **Build succeeded, 7.03s.**
- `… -class …Services.Gateways.TenantQueryGatewayTests` -> **167/167 passed** (140 before this pass; +27 from the new 304 provenance/lifecycle theories and the tenant-list provenance theory).
- `… -class …TenantsUiCompositionTests` -> **25/25 passed** (23 before; +2 from splitting the dependency test into a per-mode theory and adding the compiled-assembly seam test).
- `… (full assembly)` -> **1060/1060 passed, 0 failed, 0 skipped.**

**AC3 closure run 2026-07-26** (Tenants `11d6992` — working tree clean, commit reachable on
`origin/main`, superproject gitlink already at this SHA). Same Debug source-mode flags as above.

- `dotnet restore …/Hexalith.Tenants.UI.Tests.csproj -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false` -> **restored, 10 projects.**
- `dotnet build … --no-restore -nodeReuse:false` -> **Build succeeded. 0 Warning(s), 0 Error(s).** (7.13s)
- `… (full assembly)` -> **1060/1060 passed, 0 failed, 0 skipped.**
- Focused UX render classes (Sally's acceptance evidence) -> **204/204 passed**:
  `TruthStateBadgeTests` 5/5, `TenantLifecycleActionAvailabilityTests` 12/12,
  `TenantListSurfaceTests` 43/43, `TenantDetailSurfaceTests` 56/56, `MyTenantsSurfaceTests` 14/14,
  `GlobalAdministratorsPageTests` 29/29, `SupportSafeCopyButtonTests` 43/43,
  `PageLayoutDeclarationTests` 2/2.
- Resource parity check (EN vs FR) -> **1184 / 1184 keys, zero missing, zero orphaned.**
- Legacy Fluent v4 / FAST token scan over `src/Hexalith.Tenants.UI` -> **4 occurrences in 3 files, none
  on this story's surfaces**; deferred to the ledger (see the Completion Notes).

**Third-pass patch run 2026-07-27** (uncommitted Tenants working tree on baseline `11d6992`):

- `dotnet restore references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false -nodeReuse:false` -> **succeeded; 10 projects evaluated/restored**.
- `dotnet build references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-restore -nodeReuse:false` -> **Build succeeded, 0 warnings, 0 errors**.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-build --no-restore -nodeReuse:false --filter "FullyQualifiedName~TenantQueryGatewayTests"` -> **191/191 passed**.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-build --no-restore -nodeReuse:false --filter "FullyQualifiedName~TruthStateBadgeTests|FullyQualifiedName~TenantLifecycleAvailabilityTests"` -> **31/31 passed**.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-build --no-restore -nodeReuse:false --filter "FullyQualifiedName~TenantsUiCompositionTests"` -> **29/29 passed**.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-build --no-restore -nodeReuse:false` -> **1090/1090 passed, 0 failed, 0 skipped**.
- `dotnet restore references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj -p:UseHexalithProjectReferences=false -p:Configuration=Release -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false -nodeReuse:false` -> **succeeded; Release/package closure restored**.
- `dotnet build references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Release -p:UseHexalithProjectReferences=false -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-restore -nodeReuse:false` -> **Build succeeded, 0 warnings, 0 errors**.
- `git -C references/Hexalith.Tenants diff --check` and `git diff --check` -> **passed**.

**Final acceptance and regression run 2026-07-27** (clean Tenants
`55e6000a41e7846868ff7512b79e5f7a36464a37`, published at `origin/main`, and consumed by the
superproject gitlink):

- `gh api repos/Hexalith/Hexalith.Tenants/collaborators/jpiquot/permission --jq .permission` -> **admin**; `git -C references/Hexalith.Tenants show -s --format='%H%n%an <%ae>%n%cn <%ce>%n%s' 55e6000a41e7846868ff7512b79e5f7a36464a37` confirms Jérôme Piquot is author and committer.
- `dotnet restore tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false -nodeReuse:false` -> **succeeded**.
- `dotnet build tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false --no-restore -nodeReuse:false -m:1` -> **Build succeeded, 0 warnings, 0 errors**. The first non-serialized attempt hit a transient `GenerateDepsFile` output lock; the prescribed serialized retry passed.
- Focused Debug/source tests -> **badge/action 31/31**, **composition 29/29**, **gateway 191/191**, and **focused UX render classes 209/209** passed.
- Full Debug/source UI assembly -> **1090/1090 passed, 0 failed, 0 skipped**.
- Release/package restore and serialized build -> **succeeded, 0 warnings, 0 errors**; full Release/package UI assembly -> **1090/1090 passed**.
- Configured Release/package unit projects -> **1473/1473 passed**: Contracts 113, Client 50, Testing 181, Sample 39, UI 1090.
- Serialized Release/package Server lane -> **738/738 passed**.
- Release/package DAPR/Aspire integration lane -> **167 passed, 1 scheduled 500K-event performance test skipped, 0 failed**.
- EN/FR resource parity -> **1189/1189 keys**, zero missing and zero orphaned. Six legacy Fluent v4/FAST token occurrences remain outside Story 2.6-owned surfaces and stay deferred.
- `dotnet restore Hexalith.Tenants.slnx -p:UseHexalithProjectReferences=false -p:Configuration=Release -p:HexalithMemoriesFromSource=false -p:HexalithCommonsFromSource=false -nodeReuse:false` remains a broad-gate environment blocker because the solution explicitly lists uninitialized nested `references/*` projects; repository policy forbids initializing those nested submodules. Every configured test project was therefore built and run individually through the fallback ladder above.
- `git -C references/Hexalith.Tenants diff --check`, root `git diff --check`, the new-artifact no-index whitespace check, and File List reconciliation -> **passed**.

**Correction (2026-07-26 second-pass review).** The 2026-07-15 numbers above pin the evidence to `56c506c`
exactly: at that commit the gateway class had 50 `[Fact]` + 53 `[InlineData]` = 103 executed tests and the
composition class had 16. The story's *own* second implementation commit `8ab537e` — the one that added the
lifecycle theories constituting the AC2 evidence — raised the gateway class to 126, and Tenants `42f0c5c`
to 140. No line in this story previously described any state containing the story's full implementation.

### Completion Notes

- AC1 implementation evidence is green: the resolved Debug/source and Release/package dependency
  closures retain the typed Tenants client seam and exclude the external API host, REST generator,
  and domain-service host. MVC discovery and in-process endpoint inventories are empty for forbidden
  API surfaces.
- Story 2.11 owns provenance/lifecycle classification and gateway consumer proof. This review keeps
  that boundary explicit while reconciling its `304` rationale and tests with the owner-selected
  fail-closed policy.
- AC3's required operational lifecycle states are now representable without widening the freshness
  enum. Freshness and `ProjectionLifecycleState` render independently as localized, non-colour-only
  indicators across tenant detail, tenant list, memberships, global administrators, audit, and empty
  collection states. Surface-level status regions announce lifecycle transitions without making row
  badges live.
- Sally's fresh 2026-07-27 acceptance artifact approves the newly representable operational-state
  UI at exact Tenants SHA `55e6000a41e7846868ff7512b79e5f7a36464a37`; the older `11d6992`
  artifact remains historical evidence for its narrower baseline only.
- The exact-SHA maintainer gate is satisfied under the accepted direct admin-authored model:
  `jpiquot` has repository admin permission, authored and committed `55e6000a`, published it at
  `origin/main`, and the EventStore gitlink consumes exactly that identity.
- The owner expanded Story 2.6 scope for the fourth pass. Member, configuration, metadata,
  tenant-lifecycle, and global-administrator high-impact mutations now require projection-confirmed
  current lifecycle evidence and fail closed for `Unknown` or any operationally non-current state.
- Fourth-pass validation is green: Release/package build with warnings as errors completed with
  0 warnings and 0 errors, and the full Tenants UI suite passed 1583/1583. Dependency-mode,
  route-guard, gateway, component, mutation-gate, and empty-surface regressions run in that suite.
- Story status is `done`: all 11 fourth-pass HIGH/MEDIUM patches are resolved. The current Tenants
  changes remain uncommitted because no commit was requested.

### File List

**Story 2.6-owned Tenants presentation/host files (modified):**
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/_Imports.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Pages/GlobalAdministratorsPage.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Pages/TenantDetailPage.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Shared/TruthStateBadge.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Audit/AuditDataGrid.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Lifecycle/TenantLifecycleActionAvailability.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Members/MemberAccessReview.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/TenantConfigurationView.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/TenantDataGrid.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Users/MyTenantsDataGrid.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Resources/TenantsResources.resx`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Resources/TenantsResources.fr.resx`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/GlobalAdministrators/GlobalAdministratorRow.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/GlobalAdministrators/GlobalAdministratorsSnapshot.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantAudit/TenantAuditRow.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantAudit/TenantAuditSnapshot.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantDetail/TenantDetailSnapshot.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantDetail/TenantLifecycleAvailability.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantList/TenantListRow.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/TenantList/TenantListSnapshot.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/UserTenants/UserTenantMembershipRow.cs`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/State/UserTenants/UserTenantMembershipSnapshot.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/TruthStateBadgeTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/State/TenantLifecycleAvailabilityTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsUiCompositionTests.cs`

**Fourth-pass additions to the Story 2.6-owned inventory:**
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Pages/TenantAuditPage.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Pages/TenantsWorkspace.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Shared/ProjectionLifecycleBadge.razor` (added)
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Shared/ProjectionLifecycleStatus.razor` (added)
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Configuration/RemoveTenantConfigurationFlow.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Configuration/SetTenantConfigurationFlow.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Configuration/TenantConfigurationManagement.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Tenants/Metadata/EditTenantMetadataFlow.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Users/MyTenantsPanel.razor`
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Components/Users/UserMembershipLookupPanel.razor`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/AuditEvidenceEntryPointTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/EditTenantMetadataFlowTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/GlobalAdministratorsPageTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/MyTenantsSurfaceTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/RemoveTenantConfigurationFlowTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/SetTenantConfigurationFlowTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/TenantAuditPageTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/TenantDetailSurfaceTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/TenantLifecycleActionAvailabilityTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Components/TenantListSurfaceTests.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/TenantsWorkspaceTests.cs`

**Story 2.11-owned gateway consumer files (modified and cited here):**
- `references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs`
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.UI.Tests/Services/Gateways/TenantQueryGatewayTests.cs`

The pre-fourth-pass paths above are committed at approved SHA
`55e6000a41e7846868ff7512b79e5f7a36464a37`. Fourth-pass changes are verified but uncommitted.

**Artifacts (added):**
- `_bmad-output/implementation-artifacts/evidence/story-2-6/ux-review-sally-2026-07-26.md`
- `_bmad-output/implementation-artifacts/evidence/story-2-6/ux-review-sally-2026-07-27.md`

**Artifacts (modified):**
- `_bmad-output/initiative-eventstore/archive-v6/implementation/2-6-tenants-ui-client-library-alignment-and-ux-evidence.md`
- `_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-query-provenance-consumption-in-generated-rest-and-tenants-plan.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`
- `_bmad-output/implementation-artifacts/deferred-work.md`

### Change Log

- 2026-07-15: Revalidated the completed provenance and UI-boundary patches in Debug/source mode: build 0 warnings/errors, gateway tests 103/103, composition tests 16/16, and full Tenants UI tests 881/881. Added the exact file inventory and retained `in-progress` because UX/maintainer approval and an exact committed Tenants SHA remain unavailable.
- 2026-07-26: Second-pass adversarial code review over the **current state** of the four File List files at Tenants `42f0c5c` (four layers, 61 raw findings). Established that this story's production change is 29 lines, and routed findings on that boundary. Applied 22 patches: 12 from this pass plus 9 first-pass items unblocked by the cleared submodule-approval gate, and the owner-chosen AC1 strengthening. Verified green — gateway `167/167` (was 140), composition `25/25` (was 23), full assembly `1060/1060`. One finding dismissed after verification as intended behaviour (lifecycle-only 304 clearing a stale claim); one attribution corrected (`ResolveDetailKindForFreshness` died in `b73093b`, not here); nine pre-existing defects deferred to the ledger, two of them HIGH. Status stays `in-progress`: the AC3 gates (Sally's UX review, Tenants maintainer approval, exact **approved** SHA) are still unmet, the mutation-gate fail-open is routed to Story 2.11, and the Tenants edits are uncommitted.
- 2026-07-26: **AC3 closed; story advanced to `review`.** Ran Sally's focused UX acceptance review at Tenants `11d6992` and recorded it as a dedicated evidence artifact — approved across all eight applicable UX rules (component sources, no theme redefinition, non-colour-alone state encoding, forced-colors, live-region/focus division, support-safe EN/FR copy at exact 1184/1184 parity, fail-closed denial UX, accordion page sections) on **204/204** focused bUnit render tests. Obtained Tenants maintainer approval and pinned the exact approved SHA `11d69920526f9881ad8c2216b28e82e497543c67`, which is also the SHA the superproject gitlink consumes. Revalidated at that SHA: build 0 warnings/0 errors, full Tenants UI assembly **1060/1060**. Closed the last open review finding by routing (mutation-gate fail-open is 2.11-owned, recorded in the ledger and in the 2.11 story). Deferred one new UX finding not attributable to this story: four legacy Fluent v4/FAST tokens in three stylesheets outside its File List. Corrected the stale claim that the Tenants edits were uncommitted — they are committed and published.
- 2026-07-27: Third-pass review resolved three owner decisions and applied all ten accepted patches. Kept AC3 authoritative; introduced lifecycle state alongside freshness and rendered all four previously collapsed operational states across five UI surfaces; hardened action denial, dependency closure, MVC discovery, endpoint matching, process cleanup, and 200/304 verification. Re-established Story 2.11's exclusive gateway-consumer ownership. Automated evidence is green (gateway 191/191, lifecycle badge/action 31/31, composition 29/29, full UI 1090/1090, Debug/source and Release/package builds at 0 warnings/errors). Returned the story to `in-progress` because the new Tenants changes are uncommitted and require a new exact approved SHA plus focused UX and maintainer acceptance.
- 2026-07-27: **Final acceptance gates closed; story advanced to `review`.** Pinned committed Tenants SHA `55e6000a41e7846868ff7512b79e5f7a36464a37`, verified it at `origin/main` and in the EventStore gitlink, and confirmed the accepted admin-authored maintainer authority chain. Sally's fresh SHA-bound review approved the four operational lifecycle presentations across the five required UI surfaces. Fresh validation passed 209/209 focused UX renders, 1090/1090 UI tests in both dependency modes, 1473/1473 configured unit tests, 738/738 Server tests, and 167 integration tests with only the scheduled performance case skipped. The broad `.slnx` restore remains environment-blocked by intentionally uninitialized nested submodules, so the complete project matrix was validated individually per the fallback policy.
- 2026-07-30: **Fourth-pass review complete; story advanced to `done`.** Resolved all 11 accepted HIGH/MEDIUM patches after four owner decisions: lifecycle-confirmed gates now cover all affected high-impact mutations; lifecycle and freshness render independently; aggregate live regions cover empty surfaces without noisy row announcements; lifecycle-less projection-backed `304` responses fail closed; open flows re-evaluate changed evidence; route and restore guardrails are hardened; detail failures preserve resolved lifecycle; and consumer render coverage reaches actual pages and grids. Release/package build passed with 0 warnings and 0 errors; the full UI suite passed 1583/1583. Changes remain uncommitted by design.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR13 in the approved v6 planning sources.
- R6 — FR15 in the approved v6 planning sources.
- R13 — FR34 in the approved v6 planning sources.
- R23 — NFR14 in the approved v6 planning sources.
- R24 — NFR15 in the approved v6 planning sources.
