---
title: 'Story 2.19: Classify And Redact Query Adapter Failures'
type: bugfix
created: '2026-11-29'
status: done
review: quick
review_source: pinned
lenses_ran: [quick]
baseline_commit: 6878cb883dcc8b4f885d7168697737d0c3e5ab98
route: dispatch
review_loop_iteration: 0
story_key: 2-19-classify-and-redact-query-adapter-failures
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-2-context.md'
ticket: 19
v6_key: 2-19-classify-and-redact-query-adapter-failures
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `SubmitQueryHandler` classifies 404/501 query failures via case-insensitive substring matching (`"not found"`, `"not implemented"`), logs raw adapter text for everything except `invalid-page`/`invalid-cursor` (as does `QueryRouter`), and lets `QueryExecutionFailedExceptionHandler` echo raw `Detail` into HTTP ProblemDetails for non-paging 400, 501, and 500 responses—violating FR4-C1 and AD-10.

**Approach:** Add a shared internal classifier using exact/colon-prefixed `QueryAdapterFailureReason` constants and an explicit exact-match legacy allowlist, replacing all substring matching. Map every outcome to documented HTTP status, problem type, `reasonCode`, safe fixed `detail`, and `correlationId`, logging only canonical safe tokens and excluding raw adapter text from both ProblemDetails and structured logs.

**Decisions (owner, 2026-11-29):**
- **Legacy sentinel allowlist (Option A):** Allowlist exact case-insensitive (no substring) `"Tenant not found"`, `"No projection state available"`, and `"Not found"` → `404` (`query_projection_missing`), and `"Not implemented"` and `"Not yet implemented"` → `501` (`query_not_implemented`), in addition to all `QueryAdapterFailureReason` constants.
- **Spec size:** Keep the full spec (~1,560–2,950 tokens) rather than splitting internal adapter constant alignment.

## Boundaries & Constraints

**Always:**
- Preserve public `QueryAdapterFailureReason` wire strings, `[Obsolete]` aliases, `QueryResult` DataContract/JSON shape, `QueryExecutionFailedException` constructors, and `ErrorReferenceHandlerParityTests` JSON parity (NFR12).
- Propagate `correlationId` across all classified and unknown failure paths.
- Strip trailing `: <detail>` from recognized colon-prefixed sentinels (`invalid-page:`, `invalid-cursor:`, `invalid-envelope:`, etc.) so raw text never enters `ProblemDetails`, `QueryExecutionFailedException.Detail`, or structured log properties.
- Map unknown/arbitrary adapter text to HTTP `500` (`query_internal_error`, `"Projection query execution failed."`) even if it contains `"not found"` or `"not implemented"`, logging `"unknown-adapter-failure"`.
- Preserve `SafeDenialQueryRouter`, `QueryRouter.IsProjectionActorNotFound`, and `QueriesController.EnforceFreshnessPolicy` (`400` / `query_projection_stale`).

**Never:**
- Classify adapter failures with substring matching (`Contains`).
- Emit raw adapter text or synthetic markers in serialized `ProblemDetails` or structured log properties.
- Change `DomainQueryDispatcher`'s missing-handler message (asserted by `DomainService.Tests`), break `Tenants`/`Contracts.Tests`, edit CI/Builds, or commit `evidence/` folders.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Known 403 | `Forbidden` (exact) | `403`, `problems/forbidden`, `insufficient_permission`, detail `"Forbidden"`, `tenantId`, `correlationId`; log `Forbidden` | Fixed detail only |
| Known 400 paging | `invalid-page[: <marker>]` or `invalid-cursor[: <marker>]` | `400`, `problems/bad-request`, `query_invalid_page`, `reason=invalid-page\|invalid-cursor`, safe detail, `correlationId`; log sentinel | Marker absent from response & logs |
| Known 400 envelope | `invalid-envelope[: <marker>]` | `400`, `problems/bad-request`, `query_malformed_request`, detail `"The supplied query request is invalid."`, `correlationId`; log `invalid-envelope` | Marker absent from response & logs |
| Known 404 | `MissingProjectionState` or `NotFound=true` | `QueryNotFoundException` -> `404`, `problems/not-found`, `query_projection_missing`, detail `"The requested resource was not found."`, `correlationId` | Canonical log token only |
| Known 501 | `unsupported-query-type[: <marker>]` or `unknown-query-type[: <marker>]` | `501`, `problems/not-implemented`, `query_not_implemented`, detail `"The requested operation is not yet implemented."`, `correlationId`; log constant | Marker absent from response & logs |
| Known 500 | `missing-payload`, `actor-response-mismatch`, `serialization-failure`, `actor-exception`, `actor-not-found-infrastructure` (bare or `: <marker>`) | `500`, `problems/internal-server-error`, `query_internal_error`, detail `"Projection query execution failed."`, `retryAfter="30"`, `degradation`, safe `reason`, `correlationId`; log constant | Marker absent from response & logs |
| Legacy sentinel | Exact (case-insensitive) `"Tenant not found"`, `"No projection state available"`, `"Not found"` (`404`) or `"Not implemented"`, `"Not yet implemented"` (`501`) | Documented `404` (`query_projection_missing`) or `501` (`query_not_implemented`), safe detail, `correlationId`; log canonical legacy token (`legacy-not-found` / `legacy-not-implemented`) | No raw text echoed |
| Unknown text | `"Config key not found: <marker>"`, `"Not implemented: <marker>"`, `"Tenant not found: <marker>"`, null/whitespace | `500`, `problems/internal-server-error`, `query_internal_error`, detail `"Projection query execution failed."`, `correlationId`; log `unknown-adapter-failure` | Neither ProblemDetails nor logs contain `<marker>` or raw text |
| Direct exception | `new QueryExecutionFailedException(..., status, "raw <marker>", reasonCode)` | `QueryExecutionFailedExceptionHandler` emits fixed safe `detail` by `(StatusCode, ReasonCode, AdapterFailureReason)` (preserving `400` `query_projection_stale`) | Never echoes `queryFailure.Detail` |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.Server/Queries/QueryAdapterFailureClassifier.cs` (new) -- Shared internal classifier returning `(IsNotFound, StatusCode, ReasonCode, AdapterFailureReason, SafeDetail, SafeLogToken)`.
- `src/Hexalith.EventStore.Server/Pipeline/SubmitQueryHandler.cs:33-170` -- Replace `CreateQueryFailureException`, `GetSafeLogErrorMessage`, `IsNotFound`, `IsNotImplemented` with `QueryAdapterFailureClassifier`; log `SafeLogToken` in `Log.QueryFailed` (`EventId 1211`).
- `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:168-171,268-275,491-501` -- Use `QueryAdapterFailureClassifier.GetSafeLogToken` in `Log.QueryExecutionFailed` (`EventId 1204`) and redact raw exception text in `Log.ActorInvocationFailed` (`EventId 1202`) via `ProtectedDataDiagnosticRedactor.RedactException`.
- `src/Hexalith.EventStore/ErrorHandling/QueryExecutionFailedExceptionHandler.cs:31-118` -- Replace `GetSafeDetail` (`L88-94`) to map strictly by `(StatusCode, ReasonCode, AdapterFailureReason)`, preserving `ErrorReferenceEndpoints` parity.
- `src/Hexalith.EventStore/Queries/DaprDomainQueryInvoker.cs:81-83,103-105` -- Return `ReadModelUnavailable` when unregistered and allow `InvalidPage` alongside `InvalidEnvelope`/`InvalidCursor` (normalized to bare sentinel) on HTTP 400.
- `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs:121-140` -- Return `MissingPayload` / `SerializationFailure` constants instead of ad-hoc strings.
- `src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs:354` -- Use `QueryAdapterFailureReason.MissingProjectionState`.
- `src/Hexalith.EventStore.Contracts/Queries/QueryAdapterFailureReason.cs` & `src/Hexalith.EventStore/OpenApi/ErrorReferenceEndpoints.cs` -- Reuse unchanged; verify parity via `ErrorReferenceHandlerParityTests`.
- `docs/reference/query-api.md:94-119,209-267` -- Document reason-code mappings, legacy allowlist, and redaction.
- `tests/Hexalith.EventStore.Server.Tests/` (`SubmitQueryHandlerTests.cs`, `QueryProblemDetailsTests.cs`, `QueryRouterTests.cs`) -- Existing handler, HTTP ProblemDetails, and router tests.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Server/Queries/QueryAdapterFailureClassifier.cs` -- Add internal classifier for all `QueryAdapterFailureReason` constants and the approved exact legacy allowlist -- Centralizes classification and removes substring matching.
- [x] `src/Hexalith.EventStore.Server/Pipeline/SubmitQueryHandler.cs` -- Route failure mapping and `Log.QueryFailed` through `QueryAdapterFailureClassifier`; delete `IsNotFound`/`IsNotImplemented` -- Enforces FR4-C1 classification and log redaction.
- [x] `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs` -- Use `QueryAdapterFailureClassifier.GetSafeLogToken` in `Log.QueryExecutionFailed` and redact `Exception` in `Log.ActorInvocationFailed` -- Keeps raw adapter/exception text out of router logs.
- [x] `src/Hexalith.EventStore/ErrorHandling/QueryExecutionFailedExceptionHandler.cs` -- Return fixed safe details in `GetSafeDetail` without echoing `queryFailure.Detail` -- Defense-in-depth HTTP redaction with OpenAPI parity.
- [x] `src/Hexalith.EventStore/Queries/DaprDomainQueryInvoker.cs`, `HandlerAwareQueryRouter.cs`, and `src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs` -- Emit `QueryAdapterFailureReason` constants and allow `InvalidPage` on HTTP 400 -- Aligns internal adapters with canonical codes.
- [x] `tests/Hexalith.EventStore.Server.Tests/Pipeline/Queries/SubmitQueryHandlerTests.cs`, `ErrorHandling/QueryProblemDetailsTests.cs`, and `Queries/QueryRouterTests.cs` -- Update legacy verbatim-detail assertions and add unit + end-to-end handler-to-HTTP tests covering every I/O Matrix row, synthetic-marker absence in serialized `ProblemDetails` and structured log properties, and existing paging/auth/unsupported/not-found cases -- Proves all Story 2.19 ACs and NFR12 compatibility.
- [x] `docs/reference/query-api.md` -- Document reason-code mappings, legacy allowlist, and unknown-failure redaction -- Keeps API reference accurate.

**Acceptance Criteria:**
- Given a known reason, an allowlisted legacy sentinel, and an unknown failure containing a synthetic marker (including `"not found"` / `"not implemented"` text), when driven through `SubmitQueryHandler` and the HTTP exception-handler pipeline, then each returns its documented status, problem type, `reasonCode`, safe `detail`, and `correlationId`, and neither serialized `ProblemDetails` nor any captured structured log property or message contains the marker or raw free text.
- Given existing paging, authorization, unsupported-query, missing-resource, `SafeDenialQueryRouter`, `ErrorReferenceHandlerParityTests`, `QueryRouting.Tests`, `DomainService.Tests`, and `Contracts.Tests` suites, when run alongside the new cases, then all pass with documented statuses and safe fields preserved.

### Review Findings

- [x] [Review][Patch] Align `SafeDenialQueryRouter` to `QueryAdapterFailureClassifier` for case-variant `Forbidden`, colon-suffixed `MissingProjectionState`, and legacy not-found sentinels [src/Hexalith.EventStore.Server/Queries/SafeDenialQueryRouter.cs:71-73] — `high` (`blind-hunter`, resolved from Decision 1: call `QueryAdapterFailureClassifier.Classify(result.ErrorMessage)` in `SafeDenialQueryRouter` and update `SafeDenialQueryRouterTests.cs:330-343`).
- [x] [Review][Patch] Remove internal-only safe-denial markers (`SafeDenialForbidden`, `SafeDenialMissingProjectionState`) from `QueryAdapterFailureClassifier` so wire occurrences log `unknown-adapter-failure` [src/Hexalith.EventStore.Server/Queries/QueryAdapterFailureClassifier.cs:38,93-94] — `low` (`blind-hunter`, resolved from Decision 2: delete lines 38, 93-94 so forged wire tokens fall through to HTTP `500`, `AdapterFailureReason = null`, and `unknown-adapter-failure`).
- [x] [Review][Patch] Normalize unsupported status codes in `QueryExecutionFailedExceptionHandler` to `500` before building ProblemDetails and headers [src/Hexalith.EventStore/ErrorHandling/QueryExecutionFailedExceptionHandler.cs:38-74] — `medium` (`blind-hunter+edge-case-hunter`, resolved from Decision 3: map any status outside `{400, 403, 404, 501}` to `StatusCodes.Status500InternalServerError` so HTTP status, ProblemDetails fields, and `Retry-After`/`degradation` extensions stay consistent, and add test coverage).
- [x] [Review][Patch] Preserve safe `ex.GetType().Name` (`ExceptionType`) in `QueryRouter.Log.ActorInvocationFailed` [src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:269-273,575-588] — `medium` (`blind-hunter`). `ProtectedDataDiagnosticRedactor.RedactException(ex, "ActorInvocationFailed")` returns the same constant string for all non-protected exceptions (`TimeoutException`, `RpcException`, `ActorMethodInvocationException`, etc.), preventing operators from distinguishing failure classes unlike `GlobalExceptionHandler.cs:19` and `DaprDomainQueryInvoker.cs:139`.
- [x] [Review][Patch] Add test coverage for `SafeDenialForbidden` and `SafeDenialMissingProjectionState` wire inputs (bare and `: PrivateMarker`) asserting HTTP `500`, `AdapterFailureReason = null`, and `unknown-adapter-failure` log token [src/Hexalith.EventStore.Server/Queries/QueryAdapterFailureClassifier.cs:38,93-94] — `medium` (`verification-gap`, aligned with Decision 2).
- [x] [Review][Patch] Add direct-exception tests in `QueryProblemDetailsTests` for untrusted `ReasonCode` on `403`/`500`/`501` and allowlisted `400` `UnsupportedSearch`/`UnsupportedOrder` [src/Hexalith.EventStore/ErrorHandling/QueryExecutionFailedExceptionHandler.cs:97-110] — `medium` (`verification-gap`). Reverting `GetSafeReasonCode`'s `403`/`500`/`501` arms to `reasonCode ?? <default>` or dropping `UnsupportedSearch`/`UnsupportedOrder` currently passes all tests.
- [x] [Review][Patch] Assert `!problem.Extensions.ContainsKey("reason")` on non-400 `InvalidPage` direct exception (`404`) in `QueryProblemDetailsTests` [src/Hexalith.EventStore/ErrorHandling/QueryExecutionFailedExceptionHandler.cs:67-72] — `medium` (`verification-gap`). Changing line 67 from sanitized `reasonCode` back to raw `queryFailure.ReasonCode` leaks `"reason": "invalid-cursor"` on `404` while all tests still pass.
- [x] [Review][Patch] Clarify `actor-not-found-infrastructure` (`ReadModelUnavailable` missing domain-service registrations) and non-`Forbidden` ordinal case-sensitivity in query API reference [docs/reference/query-api.md:244,291] — `low` (`blind-hunter`). Line 291 still describes `actor-not-found-infrastructure` solely as a DAPR actor runtime error even though `DaprDomainQueryInvoker.cs:94` now emits it for missing domain-service registrations, and line 244 omits noting ordinal case-sensitivity for non-`Forbidden` canonical sentinels. (Sub-claim about `degradation` missing from line 211 was refuted: line 211 enumerates `EventStoreGatewayException`'s named properties.)
- [x] [Review][Patch] Strengthen negative and edge test assertions in `QueryProblemDetailsTests` and `DaprDomainQueryInvokerFailureTests` [tests/Hexalith.EventStore.Server.Tests/ErrorHandling/QueryProblemDetailsTests.cs:32-154] — `low` (`blind-hunter`). Assert non-`500` responses omit `Retry-After`/`degradation`, cover `CorrelationIdMiddleware` precedence on a `404` row, and cover colon-suffixed `invalid-envelope: <marker>`, JSON `"null"`, and `"Forbidden"`/`"Tenant not found"` on HTTP `400` in `DaprDomainQueryInvokerFailureTests.cs:15-77`.

#### Rejected
- `blind-hunter` (`low`): Case-sensitivity of `MissingProjectionState` (`QueryAdapterFailureClassifier.cs:73-85`) — unlikely in everyday use because producers emit the `QueryAdapterFailureReason.MissingProjectionState` constant or the short legacy string; adding a special-case `OrdinalIgnoreCase` branch breaks uniform ordinal sentinel matching and conflicts with `SafeDenialQueryRouterTests.cs:346`.
- `edge-case-hunter` (`low`): Case-sensitivity of `MissingProjectionState` (`QueryAdapterFailureClassifier.cs:70-97`) — same as above; unlikely in everyday use and requires extra branching diverging from uniform ordinal matching and `SafeDenialQueryRouterTests.cs:346`.
- `blind-hunter` (`false`): Blank/whitespace correlation IDs bypassing fallback in query exception handlers (`QueryNotFoundExceptionHandler.cs:24-26`, `QueryExecutionFailedExceptionHandler.cs:26-27`) — unreachable in production: `CorrelationIdMiddleware` always populates a non-blank validated identifier or generated ULID, `QueryExecutionFailedException` enforces `ThrowIfNullOrWhiteSpace(correlationId)`, and `QueryNotFoundException.CorrelationId` is `internal` and only set from `SubmitQuery.CorrelationId`.
- `edge-case-hunter` (`false`): Blank/whitespace correlation IDs in `QueryNotFoundExceptionHandler.cs:24-26` — same refutation as above; unreachable in production.
- `blind-hunter` (`low`): `SubmitQueryHandler` logging `MissingProjectionState` on `EventId 1211` for all `NotFound: true` route outcomes (`SubmitQueryHandler.cs:27-30`) — `QueryRouter` (`EventId 1203`) and `SafeDenialQueryRouter` (`EventId 1220`) already record distinct upstream causes, the spec I/O matrix requires a canonical log token for `NotFound=true`, and introducing a new non-contract token adds branching for negligible everyday harm.
- `blind-hunter` (`false`): Claim that `DomainQueryDispatcher.cs:71` regresses to HTTP `500` `unknown-adapter-failure` — pre-2.19 `SubmitQueryHandler` also mapped `"No query handler is registered..."` to HTTP `500` (matched neither `IsNotFound` nor `IsNotImplemented`), so no HTTP status regression occurred; moreover, the frozen Story 2.19 spec explicitly forbids changing `DomainQueryDispatcher`'s missing-handler message.
- `blind-hunter` (`low`): Missing routing-stage failure logs in `HandlerAwareQueryRouter` / `DaprDomainQueryInvoker` — pre-existing asymmetry; `SubmitQueryHandler` (`EventId 1211`) already logs every failure from this path with correlation, tenant, domain, aggregate, queryType, and canonical `SafeLogToken`, and `docs/reference/query-api.md:244` is a redaction guarantee rather than a dual-logging contract.
- `edge-case-hunter` (`low`): Colon-suffixed `AdapterFailureReason` (`invalid-page: ...`) on direct `400 InvalidPage` exception (`QueryExecutionFailedExceptionHandler.cs:67-72`) — unlikely in everyday use because `SubmitQueryHandler` always normalizes `AdapterFailureReason` via `GetSentinel` before constructing the exception and direct callers pass the category constant `QueryAdapterFailureReason.InvalidPage`; adding parsing complexity to `QueryExecutionFailedExceptionHandler`/`GetSafeDetail` is unwarranted for a pre-existing exact-match contract.

## Implementation Notes

- The same classifier supplies safe adapter diagnostics and fixed HTTP details. A router not-found flag takes precedence, and the exception carries the request correlation ID when middleware has no value.
- The exact `Forbidden` response and the bounded legacy allowlist use case-insensitive comparisons. The other canonical adapter sentinels use ordinal matching.
- Review added status-appropriate reason-code allowlisting for direct exceptions and consistent direct 404 responses. The Dapr invoker accepts client-input sentinels from unsuccessful HTTP 400 results, and actor invocation diagnostics retain their allowlisted stage.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Blind 1. Direct exception reason code can carry free text | medium | patch | The handler assigns the public constructor's reason-code argument to the serialized extension without validation. |
| Blind 2. Direct 404 response fields disagree | low | patch | The classifier supplies a 404 detail, while the HTTP handler falls back to the internal-error type and reason for the same status. |
| Blind 3. Dapr's HTTP 400 fallback is absent from the reference | low | patch | A valid remote 400 envelope with arbitrary detail becomes `actor-exception` at the Dapr transport boundary. The reference presented the submission mapping without the earlier transport fallback. |
| Blind 4. The actor invocation stage is missing from the diagnostic allowlist | low | patch | The redactor converts the supplied invocation stage to `unspecified` while the same event reports `ActorInvocationFailed`. |
| Blind 5. Adapter markers can masquerade as safe-denial policy events | false | reject | Marker-like adapter failures are 500 results in routing and submission events 1204 and 1211. A real safe-denial policy action has its own event 1220 with a separate reason property and produces a clean 404 result. |
| Blind 6. Suffixed missing-state sentinel has no matching HTTP test | low | patch | The bare sentinel and hard not-found flag can both pass if the documented suffixed form regresses. |
| Blind 7. Replay actor test accepts any missing-state reason | low | patch | Its nonempty assertion allows an arbitrary message that would classify as 500 at submission. |
| Blind 8. Handler-based payload failures lack producer checks | low | patch | A missing or invalid payload can regress to free-text diagnostics while the mocked HTTP cases still pass. |
| Blind 9. The adapter reference omits upstream routing behavior | low | patch | A recognized Dapr actor-not-found exception produces a router flag and 404. Opted-in safe denial can also convert exact Forbidden to 404 before submission. |
| Blind 10. The HTTP matrix leaves the correlation middleware unexercised | low | patch | The test supplies correlation in the query and covers the exception fallback. It has no case asserting agreement with the validated header and response middleware. |
| Edge 1. A successful payload shape can drive remote HTTP 400 classification | medium | patch | The public QueryResult constructor and JSON deserializer both accept `Success = true` alongside an error message. The HTTP 400 classifier currently reads that message as a client-input failure. |
| Edge 2. Direct 404 defaults to an internal-error type and code | low | patch | The HTTP handler has no 404 cases for title, type, or default reason. |
| Edge 3. Actor exception diagnostic reports the wrong stage | low | patch | The protected diagnostic redactor's stage switch has no invocation entry. |
| Edge 4. The Dapr safe-denial protocol retains a shared literal | false | reject | The specified adapter alignment covers missing registration, client-input 400s, and payload failures. The existing `safe-denial` protocol remains a matched producer/consumer pair and continues to yield a clean not-found result. |
| Verification 1. Missing and malformed handler payloads lack sentinel coverage | low | patch | The QueryRouting tests have no success result with missing or invalid bytes. The HTTP matrix injects the sentinels after routing. |
| Verification 2. Suffixed missing-state sentinel could regress unnoticed | low | patch | The marked hard not-found case bypasses sentinel classification. The bare canonical sentinel case does not exercise suffix stripping. |
| Verification 3. Remote HTTP 400 with a known non-400 sentinel is untested | medium | patch | Current transport cases would pass if the status guard were replaced with a check for any recognized sentinel. |

## Verification

**Commands:**
- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` -- expected: 0 warnings, 0 errors.
- Build and run `tests/Hexalith.EventStore.Server.Tests`, `QueryRouting.Tests`, `DomainService.Tests`, `Contracts.Tests`, and `RestApi.Generators.Tests` (Release `net11.0` assemblies directly) -- expected: 0 failed.
- `bash scripts/check-committed-files.sh` and `git diff --check` -- expected: pass, no forbidden evidence files.

**Local results (2026-11-29):** Checked the working tree based on `6878cb883dcc8b4f885d7168697737d0c3e5ab98`. The isolated Aspire baseline reached healthy before testing.

- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` passed with 0 warnings and 0 errors.
- The focused Server run passed 194/194 cases with no skips. It covered the adapter matrix through the HTTP exception middleware, structured log redaction, safe denial, Dapr adapter normalization, and OpenAPI error-reference parity.
- Ran the Release xUnit assemblies directly with `run-with-temp dotnet tests/Hexalith.EventStore.<Suite>.Tests/bin/Release/net11.0/Hexalith.EventStore.<Suite>.Tests.dll`. QueryRouting passed 15/15 and RestApi.Generators passed 322/322. Contracts passed 1,762 cases with two configured skips for the absent release package inventory. The focused Contracts query selection passed 164/164, and the DomainService dispatcher selection passed 4/4, including the unchanged missing-handler message.
- DomainService reported 1,557 passed, one failed, and nine configured live-service skips. The failing `ReminderTargetCatalogTests.IndexedDueWorkPrecedesBoundedDiscoveryAndPendingReadiness` timing assertion did not reproduce in the isolated rerun. Both cases passed with `-method '*.IndexedDueWorkPrecedesBoundedDiscoveryAndPendingReadiness'`.
- Server, run with `-longRunning 30 -maxThreads 2` and direct file redirection after the initial output collector failed, reported 8,786 passed, one failed, and 25 existing skips. The shared cache held a Tenants Contracts 7.0.0 archive that failed the fixture's pinned SHA-256 check. In a disposable workspace, the same-version public NuGet archive matched the pinned hash `e21f5ac7b5f332f1921f70a249ab2032b9978d56ffdd6641a0a4b94d04850bdc`. Materialized it with `dotnet msbuild tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -t:CopyPublishedTenantQuerySelectorFixture -m:1 -nodeReuse:false -v:q -p:Configuration=Release -p:NuGetPackageRoot="$TMPDIR/packages/" -p:OutDir="$TMPDIR/test-bin/"`. The isolated `dotnet "$TMPDIR/test-bin/Hexalith.EventStore.Server.Tests.dll" -method '*.AuthenticPublicTenantSevenConstructsOriginalDeclarationsAgainstExtendedContracts'` passed 1/1. The shared cache was preserved.
- `bash scripts/check-committed-files.sh` and `git diff --check` passed. Local command output is under `.artifacts/story-2-19-*.log`.

**Post-review commands:**

- `run-with-temp env DOTNET_PROCESSOR_COUNT=4 MSBUILDDISABLENODEREUSE=1 dotnet build Hexalith.EventStore.slnx -c Release -warnaserror`.
- `run-with-temp env DOTNET_PROCESSOR_COUNT=4 MSBUILDDISABLENODEREUSE=1 dotnet tests/Hexalith.EventStore.<Suite>.Tests/bin/Release/net11.0/Hexalith.EventStore.<Suite>.Tests.dll -longRunning 30 -maxThreads 2` for QueryRouting, DomainService, Contracts, and RestApi.Generators.
- For Server, ran under `TMPDIR="$PWD/.artifacts" run-with-temp bash -euo pipefail` with the same environment settings. Copied the Release Server test output to `$server_output` (`$TMPDIR/output/Release/net11.0`) so repository-relative tests could still locate the source tree. Downloaded the same-version public package and verified the pinned SHA-256 before extraction into `$TMPDIR/packages`. Ran `dotnet msbuild tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -t:CopyPublishedTenantQuerySelectorFixture -m:1 -nodeReuse:false -v:q -p:Configuration=Release -p:NuGetPackageRoot="$TMPDIR/packages/" -p:OutDir="$server_output/"`, then `dotnet "$server_output/Hexalith.EventStore.Server.Tests.dll" -longRunning 30 -maxThreads 2`.
- `run-with-temp bash scripts/check-committed-files.sh` and `git diff --check`.

**Post-review results:**

| Check | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Server.Tests with the authentic Tenants fixture | 8,797 | 0 | 25 |
| DomainService.Tests | 1,558 | 0 | 9 |
| Contracts.Tests | 1,762 | 0 | 2 |
| RestApi.Generators.Tests | 322 | 0 | 0 |
| QueryRouting.Tests | 17 | 0 | 0 |

The Release solution build completed with zero warnings and errors. The repository checks passed. All query acceptance cases and error-reference parity ran with zero skips in the focused lanes. The full Server and DomainService reruns cleared the earlier local-fixture and timing failures. The 36 full-suite skips are existing ATDD, live-service, and release-inventory cases. Logs are under `.artifacts/story-2-19-final-*.log`.

**Hosted CI, release, and approval (verified 2026-12-06):**

- The [CI run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46368785824) was triggered by a push to `main` and passed on implementation commit `a318c0d8ff045ed2721a7eec3749d0af60ba3d15`. The [build-and-test job](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46368785824/job/141680543490) concluded `success`. The counts above are from local verification, not hosted CI.
- `git merge-base --is-ancestor a318c0d8ff045ed2721a7eec3749d0af60ba3d15 v6.0.0` exited `0`, confirming that [v6.0.0](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v6.0.0) contains the implementation.
- `gh api repos/Hexalith/Hexalith.EventStore/commits/a318c0d8ff045ed2721a7eec3749d0af60ba3d15/pulls` returned `[]`. No associated GitHub PR, PR approval, or PR merge was found.
- **Retrospective approval (2026-12-06):** The user identified themselves as the maintainer and explicitly approved the shipped Story 2.19 implementation at `a318c0d8ff045ed2721a7eec3749d0af60ba3d15` in the task conversation. This records the decision outside GitHub. It does not establish a GitHub PR approval or merge, so the existing PR gate remains open and Story 2.19 stays `in-review`.
- **Closure exception:** The [maintainer recorded adoption](https://github.com/Hexalith/Hexalith.EventStore/pull/423#issuecomment-7455609094) of the [one-time closure exception](../../../sprint-change-proposal-2026-12-06-story-2-19-closure-exception.md). [PR #423](https://github.com/Hexalith/Hexalith.EventStore/pull/423) merged on 2026-12-06 at `15881c451fc6b644e6f2e60f063a6ba750b262dd`. At verification, the [required checks](https://github.com/Hexalith/Hexalith.EventStore/pull/423/checks) on final PR head `9818b6a779e189f27c65c5a9c10e3a0c1799dbc4` were still queued. Keep `in-review` until those checks pass.
- **Follow-up code review patches (2026-12-06):** Applied all 9 review patches locally on working tree (4 production files, 5 test files, 1 reference doc). `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Release -warnaserror -m:2` and `QueryRouting.Tests` passed with 0 warnings / 0 errors; focused `Server.Tests` passed 233/233 (0 failed, 0 skipped); `QueryRouting.Tests` passed 17/17 (0 failed, 0 skipped); `git diff --check` and `bash scripts/check-committed-files.sh` passed. Note: these follow-up patches are currently uncommitted in the local working tree and still require PR/CI verification before release.
- **Closure reconciliation (2026-12-14):** The 9 follow-up review patches merged to `main` via [PR #432](https://github.com/Hexalith/Hexalith.EventStore/pull/432) (`6006f014b`, 2026-12-06). Pre-existing `main` check failures on PR `#423` and PR `#432` were resolved in [PR #434](https://github.com/Hexalith/Hexalith.EventStore/pull/434) (`bb300db28`, 19/19 active checks green: [CI run 47914185684](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914185684), [Integration Tests run 47914184257](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914184257)), and `main` remained green at `d05f325e6` ([CI run 49104742669](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49104742669)). Owner confirmed superseding green CI, marked the [Story 2.19 closure exception](../../../sprint-change-proposal-2026-12-06-story-2-19-closure-exception.md) `adopted`, and confirmed Story 2.19 `done`.

## Migrated epic acceptance criteria

As an API consumer, I want a stable failure code and correlation ID that support can use without exposing adapter diagnostics.

**Requirements coverage:** Supports FR4-C1 and NFR12. Covers the server adapter, gateway error handler and compatibility with existing producers.

#### Acceptance criteria

- Map supported adapter reason codes to the documented status, problem type and safe detail. Map legacy sentinels through an explicit allowlist. Treat arbitrary legacy text as an internal failure even when it contains words such as “not found”. Carry the correlation ID through both paths.
- Drive a known reason, a legacy sentinel and an unknown failure containing a synthetic marker through the ordinary handler and HTTP error pipeline. Verify the expected status and reason. Inspect both serialized ProblemDetails and captured structured log properties for the marker. Neither surface may contain the marker or the original free text.
- Run the existing paging, authorization, unsupported-query and missing-resource cases alongside the new cases. Preserve their documented status and safe diagnostic fields when the producer supplies recognized evidence.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR4 in the approved v6 planning sources.
- R21 — NFR12 in the approved v6 planning sources.
