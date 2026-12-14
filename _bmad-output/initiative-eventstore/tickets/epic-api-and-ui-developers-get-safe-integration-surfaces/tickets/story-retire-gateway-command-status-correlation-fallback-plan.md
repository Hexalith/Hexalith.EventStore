---
title: 'Story 2.20: Retire Gateway Command-Status Correlation Fallback'
type: feature
created: '2026-12-02'
status: done
review: quick
review_source: pinned
lenses_ran: [quick]
baseline_commit: 35e5234a4de276ab1b8bdb6d8c97311364593a97
route: dispatch
review_loop_iteration: 0
context:
- '{project-root}/AGENTS.md'
ticket: 20
v6_key: 2-20-retire-gateway-command-status-correlation-fallback
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Generated REST links use `MessageId` (Story 2.15), but the gateway status GET can still resolve the same command by `CorrelationId`. Under OR21 and AD-17/AD-32, make the gateway route accept only exact, retained message identity in one explicitly authorized scope.

## Boundaries & Constraints

Keep the route, v1 identifier grammar, human authentication, explicit tenant/platform scope and domain checks, response schema, lifecycle and retry behavior. Preserve correlation IDs on accepted responses, status records, and diagnostics. Do not change workload GET, replay, admin tracing, index writes, SDK compatibility with older gateways, or generated links. Do not rewrite or backfill legacy status data.

NFR12 classifies this as a breaking HTTP behavior/OpenAPI change, not a patch or an additive deprecation. Callers polling with a distinct `CorrelationId` lose legacy success or ambiguity responses. Before upgrading, follow accepted `Location` when present or retain the accepted `messageId` and original scope. If only trace identity remains, recover the original receipt or contact support. Do not resubmit to recover status. OR21 approves the retirement direction. Release still requires an approved SemVer-major proposal and Story 3.18's inventory, baseline and consumer checks. Preserve the existing Gateway constructor ABI with an inert compatibility overload.

## I/O & Edge-Case Matrix

| Request or stored state | GET behavior |
| --- | --- |
| Exact ordinal `MessageId` in the selected authorized scope | `200` with existing status, diagnostic correlation and polling metadata |
| `CorrelationId` valid under v1 grammar, but not itself an exact `MessageId`, even with a unique or ambiguous index entry | `404` (`command-status-not-found`), no index resolution |
| Status row under requested key with missing or different retained `MessageId`, or wrong platform domain | Same `404`, no fallback |
| Malformed message ID | Existing `400` classification, no read |
| Missing authentication or invalid/unauthorized scope | Existing `401`/`403` behavior, no read |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore/Controllers/CommandStatusController.cs` — `GetStatus` already authorizes one scope. Replace exact/index/legacy passes with one `ReadStatusAsync`; reuse scope, domain and result helpers. Follow `StreamsController`'s preferred-constructor pattern; retain the exact three-argument signature/default for packaged callers, ignore its index argument.
- `src/Hexalith.EventStore/OpenApi/CommandDocumentationTransformer.cs`, `ErrorReferenceEndpoints.cs` in that directory — runtime OpenAPI and Problem Details help also describe the fallback. `ReplayController` still owns the correlation ambiguity response.
- `tests/Hexalith.EventStore.IntegrationTests/EventStore/CommandStatusIntegrationTests.cs` — authenticated gateway fixture provides status store and index. Other live polling helpers using the name `correlationId` currently submit without a separate correlation ID, so those values equal the accepted message ID.

## Tasks & Acceptance

- [x] `src/Hexalith.EventStore/Controllers/CommandStatusController.cs` — require an exact ordinal match on the stored `MessageId`, keep scope/domain checks, and remove status-only ambiguity and old wording. Keep the compatibility constructor out of normal MVC activation.
- [x] `tests/Hexalith.EventStore.Server.Tests/Commands/CommandStatusControllerTests.cs` — cover the matrix, including one scoped read, no index invocation even through the compatibility overload, malformed identity and platform isolation. Update status fixtures in `tests/Hexalith.EventStore.Server.Tests/Telemetry/EventStoreTraceTests.cs` to retain message identity.
- [x] `tests/Hexalith.EventStore.IntegrationTests/EventStore/CommandStatusIntegrationTests.cs` — submit distinct IDs, verify the stored row and correlation mapping, then assert authorized direct GET `404` and `200` respectively by correlation and message ID. Update positive/expiry seeds to carry `MessageId`.
- [x] `src/Hexalith.EventStore/OpenApi/CommandDocumentationTransformer.cs` and `src/Hexalith.EventStore/OpenApi/ErrorReferenceEndpoints.cs` — describe message-only status and replay-only ambiguity. Update `tests/Hexalith.EventStore.Server.Tests/OpenApi/{OpenApiSpecTests,ErrorReferenceEndpointTests}.cs` accordingly.
- [x] `docs/reference/command-api.md` — document affected callers, migration, scope and NFR12 impact. Align `docs/reference/problems/`, `docs/brownfield/api-contracts.md`, `docs/concepts/command-lifecycle.md` and `docs/guides/security-model.md` where they describe legacy status behavior.

**Acceptance Criteria**

- Given an authenticated submit with distinct IDs and an existing correlation index mapping, when polling the same scope by each ID, then correlation lookup fails closed with `404` and message lookup returns the matching status and both identities.
- Given an unmatched or unauthorized status request, when the gateway handles it, then only authorized exact message data can produce a response record and the index is never consulted.
- Given the published HTTP and packaged Gateway surfaces, when compared with the prior behavior, then OpenAPI and migration guidance disclose retirement, the old .NET constructor still links, and replay retains its existing `409` contract.

## Implementation Notes

- The pre-edit AppHost check below is complete. Use `run-with-temp` for ad hoc verification jobs that create temporary workspaces, keep any useful logs outside `$TMPDIR`, and wait for each test process to exit.

- Human status GET now performs one scoped read, requires an ordinal match on retained `MessageId`, and never resolves an index. Preferred MVC construction requires no index, and the original packaged constructor forwards without using it.
- The direct HTTP test submits distinct IDs and confirms both the stored status and the index mapping before checking `404` and `200`. The runtime and static references now describe status lookup and replay ambiguity separately. Replay documentation reflects its one selected scope. The SDK keeps older-gateway compatibility without advertising aliases for the current route.

- `CommandStatusIdentityLiveSidecarTests` uses the real Gateway entry point, JWT and normal Dapr store registrations backed by the existing live sidecar. It writes and independently checks the exact status row and index entry, verifies the two GET results, and deletes only its test keys.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Evidence and route |
| --- | --- | --- |
| Blind 1 — replay help implies cross-tenant search | medium | `ReplayController` resolves one explicit scope before reading only its storage tenant. Correct new replay-only guidance and assertions. Patch. |
| Blind 2 — SDK XML advertises aliases unconditionally | medium | `IEventStoreGatewayClient.GetCommandStatusAsync` documents a gateway feature this story removes. Qualify older servers and document the scope header, without changing SDK behavior. Patch. |
| Blind 3 — no modeled OpenAPI scope parameters | low | The baseline action already requires one of two headers and had no header parameters. New prose documents them, but OpenAPI client input modeling is an existing gap. Defer. |
| Blind 4 — some live pollers use the receipt's correlation ID and omit scope | medium | `ContractTestHelpers` and live smoke pollers omit the header required before this story. The traced requests do not set a separate body correlation ID, so their current IDs are equal. Defer migrating these pre-existing helpers as a separate live test maintenance task. |
| Blind 5 — missing live Dapr proof | medium | HTTP fixture substitutes both stores. Exercise the real read path with persisted exact identity and a populated index in the existing live-sidecar lane. Patch. |
| Blind 6 — first-domain-service quickstart omits scope | low | Tenant-scope authorization already required the header before this story. The quickstart's token-only example is pre-existing. Defer. |
| Blind 7 — legacy identity migration guidance incomplete | low | The lookup section rejects identity-less rows but the migration steps do not say what to expect after recovering a receipt. State the limit and support path. Patch. |
| Blind 8 — refreshed Epic 2 context drops unrelated constraints | low | Baseline context captures SignalR configurable ceilings, debug-only opaque metadata, and the query adapter log redaction requirement. Restore those constraints. Patch. |
| Blind 9 — no exercised same-scope MessageId/correlation collision | low | Existing tests prove exact status and alias failure independently, not exact precedence when the same string is indexed for another command. Strengthen positive control. Patch. |
| Blind 10 — scope rejection documentation not pinned for repeats and query selectors | low | Controller checks these cases before reads, but no test in the status matrix exercises them. Extend focused coverage with zero-read assertions. Patch. |
| Blind 11 — platform response tenantId not explained | low | `CreateStatusResult` serializes the reserved `system` storage tenant on platform status. The new platform polling guidance should tell users to keep the original platform header. Patch. |
| Blind 12 — stale deployment and recovery guide keys | low | The logical key was already `{tenant}:{messageId}:status` before Story 2.20. The three guides describe prior or incorrect key patterns. Defer. |
| Edge 1 — replay ambiguity diagnosed across scopes | medium | `TryResolveExplicitReplayScope` and one-item `tenantClaims` cannot examine all granted tenants. Same replay documentation patch as Blind 1. |
| Verification gap 1 — live store could lose retained identity without a failing HTTP test | medium | Only in-memory HTTP and a separate persisted-record test were exercised. Same live-sidecar patch as Blind 5. |
| Verification gap 2 — old alias wording could return in serialized 404 | low | The HTTP test checks type and ID, not lookup semantics. Assert the real message-only 404 detail. Patch. |
| Quick 1 — generated receipt reference directs callers to poll by correlation | medium | The checked-in `SubmitCommandResponse` page contradicted the DTO XML and the released route. Regenerate that page from the current Contracts assembly. Patch. |
| Quick 2 — SDK remarks do not say how to send scope | medium | `EventStoreGatewayClient` uses its configured `HttpClient` without supplying a scope header. Name both mutually exclusive headers and where callers can configure them. Documentation-only patch. |
| Quick 3 — historical deferred entries do not count as open | low | The four prior review entries are searchable but the checker treats their format as legacy advisory. This bookkeeping gap does not affect the endpoint or release evidence. Leave the existing entries for the ledger sweep. |
| Quick 4 — historical Epic 2 context omits other requirements | low | The reduced summary is now in the v6 archive. The current Epic 2 requirements retain provenance, tenant isolation, generated query metadata and code quality. No change to those requirements or product behavior in this reconciliation. |
| Quick 5 — naming and XML-doc style in the original tests | low | The shipped tests include public methods without XML docs and async methods without the suffix, but the exact-commit build and tests pass. Leave the historical test sources unchanged in this evidence update. |
| Quick 6 — release lane is narrower than G-COMPAT | medium | The release verifies package metadata compatibility but does not demonstrate the full separately owned 3.18 gate. Record the verified subset and keep the story open. |

## Verification

- Baseline: `EnableKeycloak=false aspire run --detach --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` exited 0. `aspire describe` showed `eventstore` running and healthy, and `aspire wait eventstore --timeout 15` confirmed it before the session was cleanly stopped with `aspire stop` for the same AppHost.
- Build `Server.Tests` and `IntegrationTests` individually with `dotnet build`, then run focused xUnit v3 classes from their assemblies with `-class`, including command status, telemetry, runtime OpenAPI/error help and replay. Record exact commands and pass/fail counts.
- Run `git diff --check`. Record the reviewed source SHA and exact-SHA required CI links before `done`. Maintainer approval/merge and the compatibility release gate are separate from local verification.

### Local verification (2026-12-02)

- `run-with-temp dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj`, `run-with-temp dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj` and `run-with-temp dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj` all passed with zero warnings and errors.
- `run-with-temp dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -noColor -class Hexalith.EventStore.Server.Tests.Commands.CommandStatusControllerTests -class Hexalith.EventStore.Server.Tests.Commands.WorkloadCommandStatusTenantBoundaryTests -class Hexalith.EventStore.Server.Tests.Telemetry.EventStoreTraceTests -class Hexalith.EventStore.Server.Tests.OpenApi.OpenApiSpecTests -class Hexalith.EventStore.Server.Tests.OpenApi.ErrorReferenceEndpointTests -class Hexalith.EventStore.Server.Tests.OpenApi.ErrorReferenceHandlerParityTests -class Hexalith.EventStore.Server.Tests.Commands.ReplayControllerTests` passed 144 tests, with none failed or skipped.
- `run-with-temp dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net11.0/Hexalith.EventStore.IntegrationTests.dll -noColor -class Hexalith.EventStore.IntegrationTests.EventStore.CommandStatusIntegrationTests -class Hexalith.EventStore.IntegrationTests.EventStore.ReplayIntegrationTests -class Hexalith.EventStore.IntegrationTests.EventStore.CommandsControllerTests -class Hexalith.EventStore.IntegrationTests.EventStore.OpenApiIntegrationTests -class Hexalith.EventStore.IntegrationTests.Security.CommandStatusIsolationTests` passed 47 tests, with none failed or skipped. The authenticated gateway fixture exercises actual MVC routing and authorization with in-memory status and correlation stores, not a deployed Dapr state store.
- `run-with-temp dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -noColor -class Hexalith.EventStore.Server.LiveSidecar.Tests.Commands.CommandStatusIdentityLiveSidecarTests` passed the live Dapr case, with none failed or skipped. It proves `404` for the indexed correlation alias and `200` with both IDs for the exact persisted message.
- Matrix audit verified one selected-scope read and existing polling metadata for an exact match despite a conflicting index mapping, no index call for unique or ambiguous aliases, the same `404` for null or non-ordinal retained IDs and wrong platform domains, and no store read on `400`, `401`, or `403`. The final suites include four repeated-header and query-selector denial cases.
- `git diff --check` passed. Local testing used baseline `35e5234a4de276ab1b8bdb6d8c97311364593a97` plus the reviewed story diff. No PR or exact-commit CI run was performed. Keep the spec `in-review` until the required CI and maintainer PR approval and merge are recorded.

### Evidence reconciliation (2026-12-06)

- **Reviewed implementation.** On an isolated checkout of `9fd733c390704edc8dec4fd6030e82ab270eb542`, `dotnet build` of `Server.Tests` and `IntegrationTests` with `-m:1 -p:UseHexalithProjectReferences=true` passed with zero warnings and errors. The class-filtered assembly commands above passed 144 server and 47 integration tests, with zero failures or skips. GitHub's `commits/{sha}/check-runs`, `commits/{sha}/status` and `commits/{sha}/pulls` endpoints reported zero check runs, zero commit statuses and no associated PR for this SHA.
- **Shipped revision.** `git merge-base --is-ancestor` confirmed that the implementation is in `c1faa0bf14cf189b24453d50611c8613e58be545`, the [v6.0.0 tag](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v6.0.0). The status controller, OpenAPI operation transformer and direct GET regression tests are unchanged between the two revisions. The [push CI run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555906) passed, with 145 matching server cases passed in `blocking-test-results`. The separate [Integration Tests run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555364) passed and its TRX confirms that the persisted Dapr exact-ID/alias test passed. [PR #420](https://github.com/Hexalith/Hexalith.EventStore/pull/420) is associated with the later revision, covers projection-notifier changes and has no recorded approval review. Neither that PR nor the release CI supplies the missing 2.20 implementation PR and exact-SHA checks.
- **2.20 compatibility inventory.** In `Hexalith.EventStore.Gateway`, the human GET route, accepted v1 grammar, exact-ID `200` with both IDs and polling metadata, and the original three-argument `CommandStatusController` constructor stay. A correlation-only or identity-less lookup no longer resolves status and returns `404`. The status operation no longer advertises `409`. Replay retains correlation lookup and its ambiguity `409`. Affected callers must follow the accepted `Location` or retain the accepted `MessageId` and original authorized scope. The `CorrelationId` remains diagnostic.
- **Package baseline.** The [v6.0.0 release run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47447856726) passed. Its [`release-evidence-47447856726-1` artifact](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47447856726/artifacts/15921708652) reports ApiCompat `11.0.100` passing all 14 manifest package comparisons from signed `4.2.0` (`aa16227bd07f0564a3026d619a5abd973e02656f`) to `6.0.0`, including Gateway. This is assembly API evidence, not proof of HTTP compatibility or full G-COMPAT.
- **Focused package-only consumer.** A temporary .NET 11 MVC consumer referenced Gateway from NuGet with no project references. It built with `dotnet build StatusConsumer.csproj --configuration Release -p:GatewayVersion=<version>` and invoked the legacy constructor. With 4.2.0, exact ID and alias returned `200`, with one index read. With 6.0.0, exact ID returned `200` with both IDs and `Retry-After: 1`, while the alias returned `404` (`command-status-not-found`) with zero index reads. The 4.2.0-compiled consumer DLL also ran unchanged against the 6.0.0 runtime package set. The unmodified 4.2.0 dependency graph failed `NU1903` on `Microsoft.AspNetCore.SignalR.StackExchangeRedis` 10.0.14. Only the scratch baseline consumer pinned 10.0.15 ([advisory](https://github.com/advisories/GHSA-wr8v-9x5q-ggcm)). Audits remained enabled and no repository dependencies changed.
- **Documentation follow-up.** Regenerated the receipt reference and its linked enum with the pinned DefaultDocumentation `1.2.6` after compiling Contracts with `-p:ApiReferenceBuild=true`. An isolated build of `tests/Hexalith.EventStore.Client.Tests/Hexalith.EventStore.Client.Tests.csproj` with `-m:1 -p:UseHexalithProjectReferences=true` passed with zero warnings and errors. The test assembly with `-noColor -class Hexalith.EventStore.Client.Tests.Gateway.EventStoreGatewayClientTests` passed 110 tests, with zero failures or skips.
- **One-time exception merged, CI pending.** The sole maintainer [explicitly approved the exception](https://github.com/Hexalith/Hexalith.EventStore/pull/424#issuecomment-7455601419) and merged [PR #424](https://github.com/Hexalith/Hexalith.EventStore/pull/424) on 2026-12-06 at 10:49 UTC as `6c3865fafc3d6266a5057b5cb3d7dd6c7a647228`. Four of seven required checks had passed when verified. `ci / build-and-test`, `ci / tenants-source-mode` and `live-sidecar` were still pending on PR head `93934613c3f833cb7948dbc1a53a2864671e20ab`. The merged proposal also requires those checks to pass before the exception takes effect. It does not waive the compatibility requirements.
- **Still open.** [Story 3.18 — Public-Surface Compatibility Baseline And Release Gate](../../epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/tickets.toml) is still planned. Its release-wide inventory, wire/generated baselines, representative package-only applications and enforced policy remain outstanding. OR21 approves the retirement direction, and the v6.0.0 release notes disclose the breaking change. Neither establishes the separately approved SemVer-major proposal required by the frozen plan. Keep 2.20 `in-review` until the implementation PR/checks requirement is addressed and the remaining compatibility requirements are recorded. Do not infer G-COMPAT closure from a published major version.

### Acceptance & closure (2026-12-14)

- **Prerequisites complete:** [Story 2.15](story-messageid-only-command-status-identity-plan.md) and [Story 3.18](../../epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-public-surface-compatibility-baseline-and-release-gate-plan.md) (`65f49f19` / [PR #434](https://github.com/Hexalith/Hexalith.EventStore/pull/434) `bb300db28`) are both `done`, with `docs/architecture/breaking-change-proposals/registry.json` anchored to signed `v6.0.0` (`c1faa0bf`).
- **Superseding green CI & exception adoption:** Pre-existing `main` check failures on [PR #424](https://github.com/Hexalith/Hexalith.EventStore/pull/424) (`6c3865faf`) were resolved in [PR #434](https://github.com/Hexalith/Hexalith.EventStore/pull/434) (`bb300db28`, 19/19 active checks green: [CI run 47914185684](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914185684), [Integration Tests run 47914184257](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914184257)), and `main` remained green at `d05f325e6` ([CI run 49104742669](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49104742669)). Owner accepted superseding green CI and marked the [Story 2.20 closure exception](../../../sprint-change-proposal-2026-12-06-story-2-20-closure-exception.md) `adopted`.
- **Retroactive `v6.0.0` SemVer-major disposition:** Because Story 2.20 already shipped in SemVer-major `v6.0.0` with OR21 direction approval, `v6.0.0` release notes, ApiCompat vs `4.2.0`, package-only consumer proof, and Story 3.18's `v6.0.0`-anchored baseline, the owner retroactively waived the separate pre-release breaking-change proposal artifact without backfilling `docs/architecture/breaking-change-proposals/registry.json` (which governs post-`v6.0.0` / `target_major >= 7` changes) and closed Story 2.20 to `done` on 2026-12-14.

## Migrated epic acceptance criteria

**Given** a command accepted with distinct `MessageId` and `CorrelationId`
**When** a caller requests `GET /api/v1/commands/status/{correlationId}` directly on the gateway
**Then** the gateway returns `404 Not Found` and does not fall back to `ICommandCorrelationIndex`
**And** `GET /api/v1/commands/status/{messageId}` continues to return the authorized command status record.

**Given** existing `CommandStatusController` and gateway integration tests
**When** the correlation fallback is retired
**Then** `CommandStatusController` no longer depends on `ICommandCorrelationIndex` for status resolution
**And** direct GET negative tests prove correlation-ID lookup fails closed beside a valid `MessageId` positive control
**And** affected callers, migration guidance, and the NFR12 classification (SemVer / deprecation impact) are documented in the story spec and `docs/reference/command-api.md`.

**Historical reconciliation (2026-11-29):** Added to the backlog by the [readiness decisions](../../../sprint-change-proposal-2026-11-29-readiness-decisions.md) per the owner decision on PRD §12 `OR21`.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R3 — FR12 in the approved v6 planning sources.
- R21 — NFR12 in the approved v6 planning sources.
