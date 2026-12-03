[← Back to Hexalith.EventStore](../../README.md)

# Query & Projection API Reference

Complete REST and SignalR reference for the Hexalith.EventStore read side, covering query execution, query preflight validation, projection invalidation, and optional projection change invalidation signals.

> **Prerequisites:** [Quickstart](../getting-started/quickstart.md) — you should have the sample running locally before using these endpoints.

## Base URL and Authentication

Find the `eventstore` service URL in the Aspire dashboard (typically `https://localhost:{port}` during local development). All HTTP paths in this document are relative to that base URL.

All HTTP endpoints on this page require a valid JWT Bearer token:

```bash
Authorization: Bearer {token}
```

For the clean-clone local experience, use the [quickstart sample UI](../getting-started/quickstart.md); it performs authentication internally. The AppHost's generated realm-user credentials are intentionally neither exposed as environment variables nor configurable as reusable defaults.

The direct HTTP examples in this reference assume that the caller supplies a short-lived token from an external or development/test identity provider configured for the EventStore authority, audience, and signing algorithm. Store that token in `TOKEN` (or provide it through your HTTP client's secure credential mechanism). `HEXALITH_ADMIN_USERNAME` and `HEXALITH_ADMIN_PASSWORD` are not part of the local AppHost contract.

> **Note:** Query endpoints enforce the same 1 MB request-body limit as the command endpoints.

## .NET Package Boundary

Downstream .NET callers should build query gateway requests with `Hexalith.EventStore.Contracts.Queries.SubmitQueryRequest` and read envelopes as `Hexalith.EventStore.Contracts.Queries.SubmitQueryResponse`. Use `Hexalith.EventStore.Client.Gateway.IEventStoreGatewayClient` when you want the package to post the request, normalize ETags, map `304 Not Modified`, deserialize typed payloads, and expose ProblemDetails as `EventStoreGatewayException`.

The HTTP client gives the query response body its own 30-second budget after headers arrive, limited further by any time remaining on a finite `HttpClient.Timeout`. Both success and error bodies keep the HTTP client's response buffer cap. A body deadline reports `EventStoreGatewayException` with status `503` and reason `gateway-timeout`. Caller cancellation still propagates as cancellation. A `304 Not Modified` has no body to read.

Pure or non-DAPR projection query adapters can implement `Hexalith.EventStore.Contracts.Queries.IProjectionActor` directly and exchange `QueryEnvelope` and `QueryResult` from Contracts. DAPR actor hosts add DAPR packages in their hosting project and expose a runtime-owned actor interface derived from `Dapr.Actors.IActor` that mirrors the same `QueryAsync(QueryEnvelope)` method. Do not reference `Hexalith.EventStore` or `Hexalith.EventStore.Server` for gateway DTOs, query adapter DTOs, or the public projection query method contract. Public gateway and projection adapter contracts live in Contracts, the HTTP convenience client lives in Client, and deterministic public adapter doubles live in Testing. See [NuGet Packages Guide](nuget-packages.md#serving-projection-queries).

## POST /api/v1/queries

Execute a query against the current projection/read model.

### Request Body

| Field               | Type   | Required | Description                                                                                                                                       |
| ------------------- | ------ | -------- | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| tenant              | string | Yes      | Tenant identifier, for example `tenant-a`.                                                                                                        |
| domain              | string | Yes      | Domain name, for example `counter` or `inventory`.                                                                                                |
| aggregateId         | string | Yes      | Aggregate identifier whose projection should be queried.                                                                                          |
| queryType           | string | Yes      | Query type name, for example `get-party`, `list-parties`, or `search-parties`.                                                                    |
| projectionType      | string | No       | Projection/read-model selector used for actor ID routing and ETag/cache metadata. If omitted, routing uses `queryType`.                           |
| payload             | object | No       | Optional JSON payload for the query. Non-empty payloads route through the payload-checksum mode when `entityId` is absent.                         |
| entityId            | string | No       | Optional entity identifier for query handlers that target a nested entity or alternate projection identity.                                        |
| projectionActorType | string | No       | Optional DAPR actor type selector. Defaults to `ProjectionActor`. This is a routing selector only, not an authorization or tenant-selection field. Must not contain colons (`:`) or dangerous characters. Maximum 64 characters. |
| paging              | object | No       | Public paging policy. `pageSize` defaults to `50`, cannot exceed `200`, and `offset` must be zero or greater. Cursor-only requests are accepted and passed downstream for handler/projection validation. |
| search              | string | No       | Public search policy. Blank or whitespace search is treated as omitted. Non-blank search is reserved and currently rejected with a stable reason code. |
| filters             | array  | No       | Public filter policy. Reserved for future query engines and currently rejected without echoing filter values.                                      |
| orderBy             | array  | No       | Public ordering policy. Reserved for future query engines and currently rejected.                                                                  |
| freshness           | object | No       | Public freshness policy. Requests that require freshness fail closed as `query_projection_stale` when authoritative freshness evidence is unavailable or stale. |

With native catalog authority, the committed declaration selects the receiver. A supplied
`projectionActorType` must match its exact actor target, or an explicitly owner-enrolled
`RouteExecutionDeclaration.CompatibilityProjectionActorTypes` entry for that HTTP projection query.
This optional collection contains 1–16 unique exact names, each at most 64 ASCII letters,
digits, dots, underscores, hyphens or plus signs. It is covered by declaration/catalog digests;
it grants no actor, scope or permission authority and never changes the committed HTTP
target, method or handler. Other selectors refuse. Omission retains default native selection.
Existing declarations without this collection retain their canonical bytes and constructor ABI.
Readers using the previous closed schema reject catalogs containing this property. Upgrade
and qualify the complete reader cohort before enabling owner selector enrollment; unchanged
constructor signatures and absent-property bytes do not make those new catalogs readable by older peers.

### Query Policy

`POST /api/v1/queries` accepts additive query policy fields so clients can adopt a stable public contract before every projection supports every behavior.

| Policy     | Current behavior |
| ---------- | ---------------- |
| Paging     | `pageSize` defaults to `50`; maximum is `200`; `offset` must be `>= 0`; cursor-only requests are accepted; cursors are opaque and limited to `4096` characters; `cursor` and `offset` together are rejected as `query_invalid_page`. |
| Search     | Blank search is normalized as omitted. Non-blank search is rejected as `query_unsupported_search`. |
| Filters    | Any filter expression is rejected as `query_unsupported_filter`. Filter values are not echoed in validation errors or ProblemDetails. |
| Ordering   | Any order expression is rejected as `query_unsupported_order`. Legacy projection ordering remains projection-defined. |
| Freshness  | `requireFresh = true` or `maxStaleness` requires authoritative producer freshness metadata. Unknown or stale freshness fails closed as `query_projection_stale`. |
| Unknown top-level fields | Rejected as `query_malformed_request` through `JsonExtensionData` capture. |

### Route Provenance and Projection Evidence Metadata

Every successful query response carries `metadata.provenance` and the matching `X-Hexalith-Query-Provenance` header. The stable values are `ProjectionBacked`, `HandlerComputed`, and `Unknown`. The selected platform route stamps this value authoritatively; clients must not infer it from `projectionType`, an ETag, request fields, or payload content. Missing, invalid, or legacy provenance is `Unknown`.

Only `ProjectionBacked` responses may carry projection freshness/version evidence or an HTTP ETag. `metadata.projectionVersion` is producer evidence about the persisted read model, while the strong HTTP `ETag` is an opaque validator for the selected representation; neither value is derived from or copied into the other. `HandlerComputed` and `Unknown` responses clear ETag, `isNotModified`, `projectionVersion`, and `isStale`, while preserving served-at, degraded state, warnings, and authoritative paging.

Projection-backed responses may also carry `metadata.lifecycle` and the exact canonical `X-Hexalith-Projection-Lifecycle` header. The stable values are `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly`; `Unknown` is the safe default and is omitted from the lifecycle header. Missing, numeric, case-variant, unknown, non-projection, cached, or body/header-contradictory lifecycle evidence becomes `Unknown`. The gateway never derives lifecycle from an ETag, HTTP `200`/`304`, payload fields, SignalR, `isStale`, or `isDegraded`.

Persisted projection timestamps classify as `Current` (including the legacy `Aging` age band) or `Stale`. Operational producers may explicitly report `Rebuilding`, `Degraded`, `Unavailable`, or `LocalOnly` only from direct authoritative evidence. Lifecycle projects one-way into legacy compatibility fields: `Current` yields `isStale = false`, `Stale` yields `isStale = true`, and states that cannot safely mean stale/current leave it null. Legacy Booleans never create a lifecycle value.

When a projection-actor query overlaps an observed erasure in the selected lifecycle scope, a successful actor read retains its payload and reports `Unknown` provenance and lifecycle. The response carries no projection version, freshness, or ETag and cannot return `304 Not Modified`.

The gateway owns HTTP validator behavior for `POST /api/v1/queries` and `POST /api/v1/queries/submit`. On `200 OK`, the .NET client uses the strong response `ETag` header as its sole validator when the body and header agree on `ProjectionBacked` provenance. On `304 Not Modified`, the client requires `ProjectionBacked` provenance and a strong ETag in the response headers. For projection-backed responses, `metadata.isNotModified` reflects the HTTP outcome. Non-projection responses leave both fields null and the client ignores their ETags, including weak ones. `metadata.servedAt` is filled only when the producer did not supply it. Missing freshness remains unknown (`isStale = null`) and is never treated as current. Request paging is only policy input; the response includes `metadata.paging` only when the producer supplies authoritative paging evidence.

`metadata.paging` can carry `pageSize`, `offset`, `nextCursor`, `totalCount`, and nullable `hasMore`. `hasMore = true` means the producer determined another page exists; `hasMore = false` means the producer determined the current page is complete; omission means the producer did not provide page-completeness evidence. The gateway does not derive `hasMore` from the requested page size, offset, cursor, or total count.

### Paging failure categories

The public gateway accepts page sizes from 1 through 200. Domain query handlers may
support a narrower range; Parties list/search handlers retain a maximum of 100.
A handler signals unsupported paging options with
`QueryAdapterFailureReason.InvalidPage` (`invalid-page`). Exact sentinels and
colon-prefixed details map to HTTP 400 with `reasonCode = query_invalid_page`,
`reason = invalid-page`, and the fixed detail `The supplied page is invalid.`.

Cursor failures continue to use `invalid-cursor`, HTTP 400,
`reasonCode = query_invalid_page`, `reason = invalid-cursor`, and
`The supplied cursor is invalid.`. `QueryExecutionFailedException` keeps its
existing constructor and adds the optional init-only `AdapterFailureReason`
property. An explicit `invalid-page` discriminator distinguishes page failures;
legacy HTTP 400 exceptions with `query_invalid_page` and no discriminator retain
the existing safe cursor response.

Rollout requires publishing the shared Contracts/Server/gateway SDK support before
a domain producer starts emitting `invalid-page`. An older gateway treats that
unknown sentinel as an internal failure. Parties adoption remains gated on a
compatible published SDK and passing pinned-package build/gateway checks; its
prepared consumer change stays unapplied until those checks can pass.

### Example

```bash
$ curl -X POST https://localhost:5001/api/v1/queries \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "tenant": "tenant-a",
    "domain": "counter",
    "aggregateId": "counter-1",
    "queryType": "GetCounter",
    "payload": {}
  }'
```

### Response — 200 OK

```json
{
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "payload": {
        "count": 1
    },
    "metadata": {
        "provenance": "ProjectionBacked",
        "lifecycle": "Current",
        "eTag": "etag-value-from-response-header",
        "isNotModified": false,
        "isStale": false,
        "servedAt": "2026-05-14T09:20:00Z"
    }
}
```

The exact shape of `payload` depends on the query handler and projection type. `metadata` is additive. The gateway includes normalized cache metadata when available. Producer-supplied metadata may also include `isStale`, `projectionVersion`, `isDegraded`, `warningCodes`, and `paging`; the gateway does not infer those fields from the request or from ETag values.

If the query pipeline returns a `200 OK` envelope with `"success": false`, the .NET gateway client treats it as a semantic gateway failure and throws `EventStoreGatewayException` with status code `200`, title `Query semantic failure`, the envelope `correlationId`, and the envelope `errorMessage` as detail. Callers should not deserialize `payload` from a failed semantic envelope.

### Conditional Requests with ETag

`POST /api/v1/queries` supports the `If-None-Match` header. Authentication, tenant/RBAC authorization, and query routing execute before comparison. The gateway emits and compares an ETag only when a `ProjectionBacked` result names its projection and the producer supplies a strong validator for the returned representation. The producer supplies an unquoted token of 1–4096 printable ASCII characters from `!` and `#` through `~`. A standalone `*` is reserved for the wildcard. An asterisk is allowed within a longer token. Producers can call `Hexalith.EventStore.Contracts.Queries.ProjectionQueryETag.Create` to derive a strong self-routing validator from a projection name and the selected representation bytes. The gateway quotes the token in the HTTP response header and includes the unquoted token in the response metadata. A matching validator may return `304 Not Modified`. Missing or invalid validators, unnamed projections, and handler-computed or unknown routes return the full response without an ETag.

Producers must assign different validators to different returned representations. Different entities can have the same per-entity revision and different payloads. Clients should reuse a cached validator only for the same tenant, caller, and exact query, including the entity ID. Requests with an exact entity `id` payload can revalidate.

For raw HTTP, send quoted entity tags in `If-None-Match`. Unquoted self-routing validators remain accepted for backward compatibility. An unquoted opaque token that cannot be decoded as a self-routing validator disqualifies the entire list, even if another member matches the producer's validator. Separate multiple validators with commas. A comma inside a quoted tag stays part of that validator. The gateway validates each header field it receives independently, so each field must contain complete validators. The ten-validator limit applies across all fields combined. The gateway rejects weak, wildcard, malformed, or oversized validators and skips comparison when self-routing validators name different projection types. Servers and proxies can also limit the combined size of all request headers before the gateway receives the request.

The .NET gateway client exposes the response ETag as an unquoted token. Pass that token or one quoted entity tag to `SubmitQueryAsync`. Use the quoted form for tokens that begin with `W/` or `w/`, for example `"W/v1"`. The client reserves an unquoted prefix for weak validators. It sends one quoted HTTP header value, so the SDK token `opaque,validator` is sent as `"opaque,validator"`. Blank inputs, weak validators, the bare wildcard `*`, and quoted tag lists produce an unconditional request. The client can forward `""` and `"*"`. The gateway skips comparison for those values and returns `200 OK` with the full response on a successful read. Use printable ASCII for validators. The default .NET HTTP transport can reject non-ASCII header values before sending the request.

```bash
$ curl -X POST https://localhost:5001/api/v1/queries \
  -H "Authorization: Bearer $TOKEN" \
  -H 'If-None-Match: "etag-value-from-previous-response"' \
  -H "Content-Type: application/json" \
  -d '{
    "tenant": "tenant-a",
    "domain": "counter",
    "aggregateId": "counter-1",
    "queryType": "GetCounter"
  }'
```

If the projection did not change, the response is:

```http
HTTP/1.1 304 Not Modified
ETag: "etag-value-from-previous-response"
X-Hexalith-Query-Provenance: ProjectionBacked
X-Hexalith-Projection-Lifecycle: Current
X-Hexalith-Projection-Version: model-v42
X-Hexalith-Served-At: 2026-10-25T08:30:00.0000000+00:00
X-Hexalith-Is-Stale: false
X-Hexalith-Warning-Codes: degraded_search
```

The bodyless response retains available metadata in the existing `X-Hexalith-Projection-Version`, `X-Hexalith-Served-At`, `X-Hexalith-Is-Stale`, `X-Hexalith-Is-Degraded`, and `X-Hexalith-Warning-Codes` headers alongside provenance and lifecycle. Projection version is opaque and independent of ETag; it is never inferred from the validator. A single version value can contain commas. The server emits a version header only when it can carry the value unchanged: wire-safe ASCII, at most 4096 characters, no controls, and no leading or trailing whitespace. If a nonempty producer version cannot survive that carrier exactly, a matching ETag retains `200` with the original payload and unchanged JSON metadata instead of losing independent version evidence on `304`. Null or empty versions retain the existing conditional behavior; version tokens are never trimmed or normalized. Served-at uses the invariant round-trip timestamp format. The .NET gateway client preserves these fields for both typed and untyped results. It ignores missing, malformed, actual multiple header values, oversized (over 4096 characters), or control-containing metadata values; it does not split a version's contents to infer duplicates. Warning codes use the existing comma-separated carrier, at most sixteen non-empty ASCII letter/digit/`-`/`_`/`.` tokens within 4096 characters. When producer warnings cannot fit that carrier, the server retains `200` with the JSON evidence. Canonical lifecycle controls the compatibility flags; legacy flags do not establish a lifecycle when lifecycle evidence is absent.

When the validator changes, the API returns `200 OK` with a new response body and an updated opaque `ETag` header. The gateway skips conditional comparison for explicit query policy inputs and for non-empty payloads outside the exact entity `id` shape. Requests that require freshness need projection-backed provenance and sufficient freshness evidence. The gateway returns `query_projection_stale` when those conditions fail.

### Error Responses

| Status                  | Condition                                           | Body                                              |
| ----------------------- | --------------------------------------------------- | ------------------------------------------------- |
| 304 Not Modified        | A route-selected `ProjectionBacked` representation matches `If-None-Match` | Empty body; provenance header remains present |
| 400 Bad Request         | Invalid query input or unsatisfied freshness policy | RFC 7807 ProblemDetails with `errors` for validation failures |
| 401 Unauthorized        | Missing or invalid JWT token                        | —                                                 |
| 403 Forbidden           | User lacks tenant or query permission               | RFC 7807 ProblemDetails                           |
| 404 Not Found           | Projection/query target not found                   | RFC 7807 ProblemDetails                           |
| 429 Too Many Requests   | Per-tenant rate limit exceeded                      | RFC 7807 ProblemDetails with `Retry-After` header |
| 500 Internal Server Error | Query adapter execution failure                   | RFC 7807 ProblemDetails with `Retry-After: 30`    |
| 501 Not Implemented     | Query type is unsupported or unknown to the adapter | RFC 7807 ProblemDetails                           |
| 503 Service Unavailable | Query dependencies unavailable                      | RFC 7807 ProblemDetails                           |

Stable gateway ProblemDetails extension names are `correlationId`, `tenantId`, `errors`, `reason`, `reasonCode`, and `retryAfter`. The .NET gateway client exposes these through named properties on `EventStoreGatewayException`. Any non-standard extensions returned by the gateway (for example `traceCode` or custom diagnostic fields) are preserved verbatim in `EventStoreGatewayException.Extensions` as `IReadOnlyDictionary<string, JsonElement>` and are excluded from the named properties to avoid duplication.

Non-auth query ProblemDetails use these stable `reasonCode` values:

| Reason code                           | Typical status | Meaning |
| ------------------------------------- | -------------- | ------- |
| `query_malformed_request`             | 400            | Unknown or malformed query policy input. |
| `query_invalid_page`                  | 400            | Invalid page size, offset, cursor/offset combination, or downstream cursor validation failure. |
| `query_unsupported_filter`            | 400            | Public filter policy was supplied before filter support is enabled. |
| `query_unsupported_search`            | 400            | Non-blank public search policy was supplied before search support is enabled. |
| `query_unsupported_order`             | 400            | Public ordering policy was supplied before order support is enabled. |
| `query_projection_missing`            | 404            | The requested projection/query target was not found. |
| `query_projection_stale`              | 400 or 503     | The request required freshness the gateway cannot currently satisfy. |
| `query_degraded_search`               | 200 metadata   | Search was served through a degraded path. |
| `query_malformed_projection_response` | 500            | A projection returned a malformed response. |
| `query_projection_timeout`            | 503            | A projection did not respond before the timeout. |
| `query_not_implemented`               | 501            | The query type or projection behavior is not implemented. |
| `query_internal_error`                | 500            | The query failed with an internal server error. |

#### Query Adapter Failures

The query submission handler classifies the outcomes it receives after routing. Each response below includes `correlationId` and the listed fixed detail. Problem type paths are relative to `https://hexalith.io`.

| Adapter outcome | HTTP status and problem type | `reasonCode` | Fixed detail |
| --- | --- | --- | --- |
| Exact `Forbidden` (case-insensitive) | `403 /problems/forbidden` | `insufficient_permission` | Forbidden |
| `invalid-page` | `400 /problems/bad-request` | `query_invalid_page` | The supplied page is invalid. |
| `invalid-cursor` | `400 /problems/bad-request` | `query_invalid_page` | The supplied cursor is invalid. |
| `invalid-envelope` | `400 /problems/bad-request` | `query_malformed_request` | The supplied query request is invalid. |
| Missing projection state or router not-found result | `404 /problems/not-found` | `query_projection_missing` | The requested resource was not found. |
| `unsupported-query-type` or `unknown-query-type` | `501 /problems/not-implemented` | `query_not_implemented` | The requested operation is not yet implemented. |
| `missing-payload`, `actor-response-mismatch`, `serialization-failure`, `actor-exception`, `actor-not-found-infrastructure`, or unrecognized failure | `500 /problems/internal-server-error` | `query_internal_error` | Projection query execution failed. |

The gateway recognizes paging, envelope, missing-state, unsupported-query, and infrastructure sentinels either bare or followed by a colon. It discards the suffix before producing response details or routing and submission logs. Paging responses include the canonical sentinel as `reason`, and adapter permission denials include `tenantId`. Adapter `500` responses include `Retry-After: 30`, `retryAfter: "30"`, `degradation: "projection-query-unavailable"`, and a fixed retry explanation in `reason`.

The legacy values `Tenant not found`, `No projection state available`, and `Not found` map to `404`. The legacy values `Not implemented` and `Not yet implemented` map to `501`. These matches are case-insensitive and require the complete string. Their log tokens are `legacy-not-found` and `legacy-not-implemented`.

Unrecognized adapter text, including blank failure messages and messages such as `Config key not found: …` or `Not implemented: …`, returns the generic `500` response and logs `unknown-adapter-failure`. Raw adapter text, cursor data, and actor exception messages are omitted from ProblemDetails and log properties.

Before submission, opted-in safe-denial routes normalize an exact `Forbidden` or missing-projection-state result to the same not-found outcome as a missing resource. For domain-handler routes, the Dapr invoker maps upstream HTTP `403` and `404` to that same outcome. The projection actor router likewise produces a not-found result when it recognizes Dapr's actor-not-found signals.

For an upstream HTTP `400`, the Dapr domain query invoker passes through a bare `invalid-envelope`, `invalid-cursor`, or `invalid-page` sentinel only when an unsuccessful query result carries that sentinel. It accepts a colon suffix and drops it. A malformed or contradictory body, or any other failure reason on HTTP `400`, falls back to `actor-exception` and becomes the generic query `500` at submission.

## Projection Query Actor Contract

Domain services that serve EventStore queries expose the implementation-neutral `QueryAsync(QueryEnvelope)` method from `Hexalith.EventStore.Contracts.Queries.IProjectionActor`. Pure adapters and test fakes can implement the neutral Contracts interface directly. DAPR actor hosts should mirror that method on a local actor interface:

```csharp
public interface IPartyProjectionActor : Dapr.Actors.IActor
{
    Task<QueryResult> QueryAsync(QueryEnvelope envelope);
}

public sealed class PartyProjectionActor : Actor, IPartyProjectionActor
{
    public Task<QueryResult> QueryAsync(QueryEnvelope envelope)
    {
        // Read envelope.QueryType, envelope.EntityId, and envelope.Payload.
        // Return QueryResult.FromPayload(json, projectionType: "party").
    }
}
```

`PartyProjectionActor` is a DAPR actor because the hosting project chooses to inherit from `Actor` and expose a runtime-owned interface derived from `Dapr.Actors.IActor`. The Contracts interface itself does not inherit `Dapr.Actors.IActor` and does not require a DAPR package reference. Non-DAPR adapters and test fakes can implement the neutral `IProjectionActor` interface directly.

`QueryEnvelope` is the projection query wire envelope. Its fields are `TenantId`, `Domain`, `AggregateId`, `QueryType`, UTF-8 JSON `Payload` bytes, `CorrelationId`, `UserId`, and optional `EntityId`. `ToString()` redacts payload bytes and should be used instead of logging raw query payloads.

`QueryResult` is the actor response. Successful results carry UTF-8 JSON `PayloadBytes`, optional `ProjectionType`, and optional `QueryResponseMetadata`; failures set `Success = false` and a coarse adapter-edge `ErrorMessage`. Use the public `QueryAdapterFailureReason` constants for stable adapter-edge categories:

| Category                         | Meaning                                                                  |
| -------------------------------- | ------------------------------------------------------------------------ |
| `missing-payload`                | Actor returned success without payload bytes.                            |
| `invalid-envelope`               | Query envelope was malformed or incompatible.                            |
| `invalid-page`                   | Paging options exceed the handler's supported range; safe HTTP 400.       |
| `invalid-cursor`                 | Cursor validation failed; safe HTTP 400 without protected input details. |
| `actor-response-mismatch`        | Actor returned null or an incompatible response shape.                   |
| `unsupported-query-type`         | Actor does not support the query type.                                   |
| `serialization-failure`          | Payload bytes could not be serialized/deserialized as the public shape.  |
| `actor-exception`                | Actor invocation failed before a valid adapter response was returned.    |
| `unknown-query-type`             | Query type is unknown to the projection adapter.                         |
| `actor-not-found-infrastructure` | DAPR actor runtime reported missing actor registration or actor address. |
| `Forbidden`                      | The caller lacks permission to execute the query.                        |
| `No projection state available for this aggregate` | The target aggregate has no projection state.       |

Story 22.4 owns non-auth query taxonomy, paging/filter/freshness policy, and detailed query behavior. Story 22.3 owns tenant/RBAC enforcement before query actor invocation, ETag comparison, cache lookup, and any not-found/missing-projection response.

### Actor Type and ID Routing

EventStore uses three deterministic actor ID modes. Routing segments must not contain `:`. The 11-character checksum is a deterministic routing key, not a uniqueness, authorization, or security proof.

| Query shape       | Request fields                                             | Actor ID format                    | Example                                  |
| ----------------- | ---------------------------------------------------------- | ---------------------------------- | ---------------------------------------- |
| Entity `GetParty` | `projectionType = "party"`, `entityId = "party-42"`        | `{projectionType}:{tenant}:{id}`   | `party:tenant-a:party-42`                |
| List parties      | `projectionType = "party-list"`, empty payload, no entity  | `{projectionType}:{tenant}`        | `party-list:tenant-a`                    |
| Search parties    | `projectionType = "party-search"`, non-empty JSON payload  | `{projectionType}:{tenant}:{hash}` | `party-search:tenant-a:A5BYxvLAy0k`      |

If `projectionType` is omitted, EventStore uses `queryType` as the first actor ID segment for compatibility. If `projectionActorType` is omitted, EventStore uses DAPR actor type `ProjectionActor`; otherwise it uses the supplied actor type selector. `projectionActorType` does not bypass authentication, authorization, tenant validation, or future Story 22.3 policy. The field must not contain colons (`:`, reserved as the actor ID segment separator) or dangerous characters; it is limited to 64 characters. These constraints are enforced at the gateway validator before the value reaches the actor proxy factory.

Projection update and rebuild endpoints change read-model state and invalidate actor caches. Query actors serve read-model data and may supply a validator bound to the representation they return.

## POST /api/v1/queries/validate

Perform a preflight authorization check for a query without executing it. This is useful when a client wants to know whether a user can access a projection before rendering a screen or enabling a refresh action.

### Request Body

| Field       | Type   | Required | Description                                                             |
| ----------- | ------ | -------- | ----------------------------------------------------------------------- |
| tenant      | string | Yes      | Tenant identifier to authorize against.                                 |
| domain      | string | Yes      | Target domain name.                                                     |
| queryType   | string | Yes      | Query type name.                                                        |
| aggregateId | string | No       | Optional aggregate identifier for resource-scoped authorization checks. |

### Example

```bash
$ curl -X POST https://localhost:5001/api/v1/queries/validate \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "tenant": "tenant-a",
    "domain": "counter",
    "queryType": "GetCounter",
    "aggregateId": "counter-1"
  }'
```

### Response — 200 OK

```json
{
    "isAuthorized": true,
    "reason": null,
    "reasonCode": null
}
```

If authorization fails, the endpoint still returns `200 OK`, but `isAuthorized` is `false`; `reason` is safe human-readable detail and `reasonCode` is the stable machine-readable denial category. Runtime query submission returns RFC 7807 401/403/503 responses for authentication, authorization, and validator-infrastructure failures.

## POST /projections/changed

Notify the Command API that a projection changed so it can regenerate the actor-cache stamp and optionally broadcast a SignalR refresh signal.

This endpoint is designed for internal projection/update flows rather than browser clients. The current implementation consumes a `ProjectionChangedNotification` payload:

| Field          | Type   | Required | Description                                                                   |
| -------------- | ------ | -------- | ----------------------------------------------------------------------------- |
| projectionType | string | Yes      | Kebab-case projection name, for example `counter` or `order-list`.            |
| tenantId       | string | Yes      | Kebab-case tenant identifier.                                                 |
| entityId       | string | No       | Optional entity identifier reserved for finer-grained invalidation scenarios. |

### Example Payload

```json
{
    "projectionType": "counter",
    "tenantId": "tenant-a",
    "entityId": "counter-1"
}
```

The API uses this signal to refresh the actor-cache stamp and, when SignalR is enabled, broadcast a `ProjectionChanged` message to subscribed clients in the corresponding `{projectionType}:{tenantId}` group.

## SignalR Hub: /hubs/projection-changes

The Command API can expose an optional SignalR hub at:

```text
/hubs/projection-changes
```

SignalR notifications are invalidation signals only. They do not contain projection data, ETags, command status, or a replay of missed signals. The Query API remains the authoritative source for current projection state.

### Hub Methods

| Direction       | Method                                        | Description                                         |
| --------------- | --------------------------------------------- | --------------------------------------------------- |
| Client → Server | `JoinGroup(projectionType, tenantId)`         | Subscribe the connection to a projection group.     |
| Client → Server | `LeaveGroup(projectionType, tenantId)`        | Unsubscribe the connection from a projection group. |
| Server → Client | `ProjectionChanged(projectionType, tenantId)` | Notify the client that the projection changed.      |

Group names use the format:

```text
{projectionType}:{tenantId}
```

Both values must be non-empty and must not contain `:`.

### Using Hexalith.EventStore.SignalR

The `Hexalith.EventStore.SignalR` package provides `EventStoreSignalRClient`, which wraps `Microsoft.AspNetCore.SignalR.Client` with automatic reconnect and automatic group rejoin.

```csharp
await using var client = new EventStoreSignalRClient(
    new EventStoreSignalRClientOptions
    {
        HubUrl = "https://localhost:5001/hubs/projection-changes",
        AccessTokenProvider = () => Task.FromResult<string?>(token),
    });

await client.SubscribeAsync("counter", "tenant-a", () =>
{
    // Re-run POST /api/v1/queries here.
});

await client.StartAsync();
```

Use `EventStoreSignalRClientOptions.AccessTokenProvider` when the hub requires bearer authentication. Use `RetryPolicy` to supply the SignalR reconnect policy, and `ConfigureHttpConnection` to customize the underlying HTTP connection options. These settings affect the hub connection; they do not change the Query API responsibility for current projection data.

`ConfigureHttpConnection` is invoked after `AccessTokenProvider` is wired, so a delegate that sets `connectionOptions.AccessTokenProvider` will override the dedicated option. Pick one place to supply the bearer token.

### Connect and Reconnect Responsibilities

A common pattern is:

1. Call `POST /api/v1/queries` at the lifecycle moment your component or service exposes first (typically component initialization or service startup) to establish baseline state, then cache the `ETag`.
2. Join the SignalR group for the relevant projection type and tenant.
3. When `ProjectionChanged` fires, re-run the query with `If-None-Match`.
4. Refresh only when the API returns `200 OK`; keep the cached UI when it returns `304 Not Modified`.

The order of steps 1 and 2 is not significant before `StartAsync()` is called: `EventStoreSignalRClient` queues `JoinGroup` calls until the connection starts, and no `ProjectionChanged` callback can fire before that point. The numbered order above is a recommended reading order, not a required execution order.

Automatic reconnect and group rejoin restore future notification delivery only. They do not replay notifications missed while the connection was down. After a known reconnect, browser resume, page restore, or other known downtime, clients that display projection data should re-query the Query API for the projections they show.

The current `EventStoreSignalRClient` rejoins tracked groups internally after reconnect, but it does not expose a public reconnected event or callback for application refresh logic. Applications that need reconnect-aware refresh should use lifecycle signals they can observe, such as browser online/resume events, page restore events, explicit user refresh, or host-specific connection monitoring, then re-query the HTTP Query API.

Do:

- Query on initial load before relying on future `ProjectionChanged` callbacks.
- Re-query after known reconnect, browser resume, page restore, or known downtime.
- Treat SignalR notifications as refresh hints and use `If-None-Match` to avoid replacing unchanged UI state.

Do not:

- Treat `ProjectionChanged` as projection data.
- Treat SignalR as a command-status, ETag, or missed-notification replay channel.
- Infer exact reconnect timing from the EventStore contract; reconnect timing is governed by the configured SignalR retry policy.

The sample Blazor UI demonstrates three client reactions to this signal-only model: persistent notification, silent reload, and selective component refresh. See [Sample Blazor UI](../guides/sample-blazor-ui.md) for the UI behavior, command feedback boundary, and smoke-test evidence format.

## Projection Type Naming

Projection type names are base64url-encoded inside self-routing ETags. Replay projections use the format `{base64url(projectionType)}.{base64url(digest)}`, where `digest` is the first 16 bytes of SHA-256 over the returned state's persisted bytes. The separate actor-cache stamp uses a generated GUID in the suffix. Both use the URL-safe alphabet with padding stripped. Short projection type names keep HTTP ETags compact.

| Recommended | Avoid | Reason |
|-------------|-------|--------|
| `order-list` | `mycompany-sales-projections-order-list-projection` | Short name = compact ETag |
| `product-catalog` | `ecommerce-inventory-readmodels-product-catalog-readmodel` | No namespace needed |
| `user-profile` | `application-layer-identity-projections-user-profile-v2` | No version suffix needed |

**Guidelines:**

- Use short kebab-case names (e.g., `order-list`, `product-catalog`, `user-profile`) — the API validator enforces the pattern `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`
- Omit namespace prefixes — projection type names are already scoped by tenant and domain
- Omit suffixes like `-projection`, `-readmodel`, or version numbers — these add bytes without adding clarity
- The `projectionType` field in `POST /projections/changed` and SignalR group names uses the same short name

> **Reference:** FR64 — projection type names should be short for compact ETags.

## Next Steps

**Next:** [NuGet Packages Guide](nuget-packages.md) — choose the packages needed for your host, domain service, tests, and real-time clients

**Related:** [Command API Reference](command-api.md) | [Architecture Overview](../concepts/architecture-overview.md) | [Quickstart](../getting-started/quickstart.md)
