---
title: 'Story 2.19: Classify And Redact Query Adapter Failures'
type: 'bugfix'
created: '2026-11-29'
status: 'ready-for-dev'
route: 'dispatch'
review_loop_iteration: 0
story_key: '2-19-classify-and-redact-query-adapter-failures'
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-2-context.md'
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
- [ ] `src/Hexalith.EventStore.Server/Queries/QueryAdapterFailureClassifier.cs` -- Add internal classifier for all `QueryAdapterFailureReason` constants and the approved exact legacy allowlist -- Centralizes classification and removes substring matching.
- [ ] `src/Hexalith.EventStore.Server/Pipeline/SubmitQueryHandler.cs` -- Route failure mapping and `Log.QueryFailed` through `QueryAdapterFailureClassifier`; delete `IsNotFound`/`IsNotImplemented` -- Enforces FR4-C1 classification and log redaction.
- [ ] `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs` -- Use `QueryAdapterFailureClassifier.GetSafeLogToken` in `Log.QueryExecutionFailed` and redact `Exception` in `Log.ActorInvocationFailed` -- Keeps raw adapter/exception text out of router logs.
- [ ] `src/Hexalith.EventStore/ErrorHandling/QueryExecutionFailedExceptionHandler.cs` -- Return fixed safe details in `GetSafeDetail` without echoing `queryFailure.Detail` -- Defense-in-depth HTTP redaction with OpenAPI parity.
- [ ] `src/Hexalith.EventStore/Queries/DaprDomainQueryInvoker.cs`, `HandlerAwareQueryRouter.cs`, and `src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs` -- Emit `QueryAdapterFailureReason` constants and allow `InvalidPage` on HTTP 400 -- Aligns internal adapters with canonical codes.
- [ ] `tests/Hexalith.EventStore.Server.Tests/Pipeline/Queries/SubmitQueryHandlerTests.cs`, `ErrorHandling/QueryProblemDetailsTests.cs`, and `Queries/QueryRouterTests.cs` -- Update legacy verbatim-detail assertions and add unit + end-to-end handler-to-HTTP tests covering every I/O Matrix row, synthetic-marker absence in serialized `ProblemDetails` and structured log properties, and existing paging/auth/unsupported/not-found cases -- Proves all Story 2.19 ACs and NFR12 compatibility.
- [ ] `docs/reference/query-api.md` -- Document reason-code mappings, legacy allowlist, and unknown-failure redaction -- Keeps API reference accurate.

**Acceptance Criteria:**
- Given a known reason, an allowlisted legacy sentinel, and an unknown failure containing a synthetic marker (including `"not found"` / `"not implemented"` text), when driven through `SubmitQueryHandler` and the HTTP exception-handler pipeline, then each returns its documented status, problem type, `reasonCode`, safe `detail`, and `correlationId`, and neither serialized `ProblemDetails` nor any captured structured log property or message contains the marker or raw free text.
- Given existing paging, authorization, unsupported-query, missing-resource, `SafeDenialQueryRouter`, `ErrorReferenceHandlerParityTests`, `QueryRouting.Tests`, `DomainService.Tests`, and `Contracts.Tests` suites, when run alongside the new cases, then all pass with documented statuses and safe fields preserved.

## Implementation Notes

## Spec Change Log

## Review Triage Log

## Verification

**Commands:**
- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` -- expected: 0 warnings, 0 errors.
- Build and run `tests/Hexalith.EventStore.Server.Tests`, `QueryRouting.Tests`, `DomainService.Tests`, `Contracts.Tests`, and `RestApi.Generators.Tests` (Release `net11.0` assemblies directly) -- expected: 0 failed.
- `bash scripts/check-committed-files.sh` and `git diff --check` -- expected: pass, no forbidden evidence files.
