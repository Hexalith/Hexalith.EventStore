[← Back to Hexalith.EventStore](../../README.md)

# Command API Reference

Complete REST API reference for the Hexalith EventStore command surface, covering command submission, status tracking, replay, and command preflight validation. Use this page to look up HTTP methods, request/response schemas, and copy-pasteable `curl` commands for building clients or testing integrations.

> **Prerequisites:** [Quickstart](../getting-started/quickstart.md) — you should have the sample running locally before using these endpoints.
> **Looking for the read side?** Query execution, query preflight validation, projection invalidation, and SignalR notifications are documented in the [Query & Projection API Reference](query-api.md).

## Base URL and Authentication

### Base URL

Find the `eventstore` service URL in the Aspire dashboard (typically `https://localhost:{port}` during local development). All endpoint paths in this document are relative to that base URL.

### Authentication

All endpoints require a valid JWT Bearer token. Include it in every request:

```bash
Authorization: Bearer {token}
```

### Token Acquisition

The clean-clone local flow uses the [quickstart sample UI](../getting-started/quickstart.md), which authenticates internally. The AppHost publishes non-secret generated usernames for local UI wiring, but keeps generated passwords secret and accepts no reusable default credentials.

The direct HTTP examples below assume a caller-controlled external or development/test identity provider configured for the EventStore authority, audience, and signing algorithm. Acquire a short-lived token from that provider and supply it through the `TOKEN` environment variable or your HTTP client's secure credential mechanism. `HEXALITH_ADMIN_USERNAME` and `HEXALITH_ADMIN_PASSWORD` are not AppHost inputs.

### Content-Type

All POST requests require the `Content-Type: application/json` header.

### Swagger UI and OpenAPI Spec

Swagger UI is available at `/swagger`. The machine-readable OpenAPI spec is available at `/openapi/v1.json` — download this spec and use it to auto-generate typed HTTP clients (e.g., via NSwag, Kiota, or OpenAPI Generator).

### Correlation ID

The optional `X-Correlation-ID` request header accepts one value of 1–128 ASCII letters, digits, or hyphens, including a leading or trailing hyphen. The gateway generates an ID for a missing or invalid header and returns the chosen ID on the response. It identifies this HTTP request for tracing and support, including the `correlationId` field on ProblemDetails. It does not set the command body's `correlationId`. That body value defaults to `messageId` and is carried on status records and events. Neither kind of correlation ID is a [status lookup key](#status-lookup-identity).

### Request Body Size Limit

All POST endpoints enforce a **1 MB (1,048,576 bytes)** maximum request body size. Requests exceeding this limit are rejected with `413 Payload Too Large` before any validation runs.

### JSON Property Casing

All request and response JSON properties use **camelCase** (e.g., `aggregateId`, `commandType`, `correlationId`). This is the ASP.NET Core `System.Text.Json` default. Do NOT use PascalCase (`AggregateId`) — it will fail silently as unbound properties, triggering a `400` validation error for "missing" fields.

### Idempotency

`messageId` and `idempotencyKey` have different contracts:

- `messageId` is the ULID-safe identity used by command status, archive, event metadata, and aggregate-local recovery checkpoints. It is not treated as opaque secret material.
- `idempotencyKey` is an optional opaque logical retry scope. EventStore derives tenant/key digests and canonical intent through a registered server-owned adapter; it never persists, logs, returns, or sends the raw value downstream.
- The command body's `correlationId` is carried on status records and events. It does not define idempotency.

For one opaque key, equivalent retries may carry fresh public `messageId` and `correlationId` values. EventStore reuses the first writer's durable internal execution identities and current fence. A different canonical mutation conflicts. After result expiry, both equivalent and different intents receive the same consumed-key response; the key never becomes fresh again.

### API Versioning

The API is versioned via URL path (`/api/v1/`). Version lifecycle and deprecation policies are not yet defined.

### Payload Security

Command payloads are redacted in all server logs (the framework returns `[REDACTED]` for payload content). Place sensitive business data in the `payload` field, not in `extensions` metadata.

## .NET Package Boundary

Downstream .NET callers should build command gateway requests with `Hexalith.EventStore.Contracts.Commands.SubmitCommandRequest` and read accepted responses as `Hexalith.EventStore.Contracts.Commands.SubmitCommandResponse`. Use `Hexalith.EventStore.Client.Gateway.IEventStoreGatewayClient` when you want the package to post the request and map ProblemDetails into `EventStoreGatewayException`.

Do not reference `Hexalith.EventStore` or `Hexalith.EventStore.Server` just to access gateway DTOs. The command DTO wrappers under `Hexalith.EventStore.Models` are compatibility-only delegates to the Contracts DTOs. New downstream integrations should use the Contracts package directly. See [NuGet Packages Guide](nuget-packages.md#calling-the-public-http-gateway).

## POST /api/v1/commands

Submit a command for asynchronous processing.

### Request Body

| Field         | Type   | Required | Constraints                                                                                                                                                                                                                                     |
| ------------- | ------ | -------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| messageId     | string | Yes      | 1–128 ASCII letters, digits, or hyphens. Both ends must be alphanumeric. The rule applies to the entire value. Identifies the command for status and archive lookup. Client owns generation.                                                   |
| tenant        | string | Yes      | 1-64 chars, lowercase alphanumeric + hyphens, regex `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Identifies the tenant context.                                                                                                                           |
| domain        | string | Yes      | 1-64 chars, same regex as tenant. Identifies which aggregate type handles the command (e.g., `counter`, `inventory`). See [Identity Scheme](../concepts/identity-scheme.md).                                                                    |
| aggregateId   | string | Yes      | 1-256 chars, alphanumeric + dots/hyphens/underscores, regex `^[a-zA-Z0-9]([a-zA-Z0-9._-]*[a-zA-Z0-9])?$`. Identifies the specific entity instance (e.g., `counter-1`, `order-42`). See [Identity Scheme](../concepts/identity-scheme.md).       |
| commandType   | string | Yes      | 1-256 chars, no `<`, `>`, `&`, `'`, `"` characters.                                                                                                                                                                                             |
| payload       | object | Yes      | JSON object matching the command's constructor parameters. Non-object payloads (`null`, strings, numbers, arrays, booleans) are rejected with `400`.                                                                                            |
| correlationId | string | No       | 1–128 ASCII letters, digits, or hyphens in any position. Identifies related operations for tracing. **Defaults to `messageId` when omitted.**                                                                                                                     |
| extensions    | object | No       | Validator first gate: max **50** entries, keys max **100** chars, values max **1000** chars, total max **64 KB**. Sanitizer second gate (stricter): max **32** entries, keys max **128** chars, values max **2048** chars, total max **4096 bytes**. No `<`, `>`, `&`, `'`, `"` characters. Blocked injection regex (alternation pipes escaped for table rendering): `` (?i)(javascript\s*:\|on\w+\s*=\|<\s*script) ``. |
| idempotencyKey | string | No       | Opaque non-blank UTF-8 value, maximum 4,096 bytes. Accepted only for command types with a trusted server adapter. Never place this value in `messageId`, `correlationId`, `extensions`, logs, or support tickets. |

### Examples

Each example uses a fresh `messageId` (any value matching the identifier regex; ULIDs are recommended). To generate one in your shell, use any ULID tool (e.g., `ulid` CLI) or substitute a GUID — both formats pass validation.

**IncrementCounter:**

```bash
$ curl -X POST https://localhost:5001/api/v1/commands \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "messageId": "01HKQXYZ0000000000000000A1",
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "tenant": "tenant-a",
    "domain": "counter",
    "aggregateId": "counter-1",
    "commandType": "IncrementCounter",
    "payload": {},
    "idempotencyKey": "opaque-counter-adjustment-2026-07-20"
  }'
```

**DecrementCounter:**

```bash
$ curl -X POST https://localhost:5001/api/v1/commands \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "messageId": "01HKQXYZ0000000000000000B2",
    "correlationId": "b2c3d4e5-f6a7-8901-bcde-f12345678901",
    "tenant": "tenant-a",
    "domain": "counter",
    "aggregateId": "counter-1",
    "commandType": "DecrementCounter",
    "payload": {}
  }'
```

**ResetCounter:**

```bash
$ curl -X POST https://localhost:5001/api/v1/commands \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "messageId": "01HKQXYZ0000000000000000C3",
    "tenant": "tenant-a",
    "domain": "counter",
    "aggregateId": "counter-1",
    "commandType": "ResetCounter",
    "payload": {}
  }'
```

### Response — 202 Accepted

`202 Accepted` means the command was received and queued for asynchronous processing. It does NOT mean the command succeeded — poll the status endpoint to check the result.

Example response (using `curl -i`):

```http
HTTP/1.1 202 Accepted
Location: https://localhost:5001/api/v1/commands/status/01HKQXYZ0000000000000000C3
Retry-After: 1
X-Correlation-ID: 01HKQXYZ0000000000000000E5
Content-Type: application/json

{"correlationId":"01HKQXYZ0000000000000000C3","messageId":"01HKQXYZ0000000000000000C3"}
```

`Location` uses the response `messageId`: the first writer's execution id, or the submitted `messageId` when the result has none. An idempotency-key retry can therefore return a different `messageId` than the request body. `X-Correlation-ID` identifies this HTTP request for tracing and support. Middleware copies a valid request header or generates one, and it never writes the command `correlationId`.

Generated REST hosts emit `Location` only from a response `messageId` that is valid under the MessageId grammar the command contract declares. Version 1 accepts 1–128 ASCII letters, digits or hyphens with no leading or trailing hyphen. Version 2 accepts only a canonical 26-character uppercase Crockford ULID. The version comes from the contract declaration alone; no header, query or body value selects it. When the `messageId` is missing, blank or invalid for that version, when hosting validation published no declared version, or when no valid gateway status base is configured, the generated action still returns `202 Accepted` with `Retry-After: 1` and omits `Location`. A generated host never builds a status URI from `correlationId`.

When `resultPayload` is absent, the optional `resultPayloadOmissionReason` explains a known outcome. `InFlight` means processing or automatic recovery is pending. `PublishFailed` means the status record confirms publication failed and automatic recovery is unavailable. If the field is absent, use the status endpoint for the latest state. Domain rejections continue to return a typed ProblemDetails response.

### Error Responses

> **See also:** [Error Reference](./problems/index.md) for detailed documentation on each error type, including example requests/responses and resolution steps.

| Status                     | Condition                                                                                                | Body                                              |
| -------------------------- | -------------------------------------------------------------------------------------------------------- | ------------------------------------------------- |
| 400 Bad Request            | Validation failure (missing fields, regex mismatch, injection patterns)                                  | RFC 7807 ProblemDetails with `errors` dictionary  |
| 401 Unauthorized           | Missing or invalid JWT token                                                                             | —                                                 |
| 403 Forbidden              | User lacks `eventstore:tenant` claim for requested tenant                                                | RFC 7807 ProblemDetails                           |
| 404 Not Found              | Routing rejected the request before reaching the controller (e.g., unknown sub-path or pipeline 404)     | RFC 7807 ProblemDetails                           |
| 409 Conflict               | Optimistic concurrency violation (concurrent writes to same aggregate)                                   | RFC 7807 ProblemDetails                           |
| 409 Conflict               | Opaque key conflicts, is consumed with an expired replay, or has an unresolved provider outcome          | RFC 9457 Problem Details with stable idempotency fields |
| 413 Payload Too Large      | Request body exceeds 1 MB limit                                                                          | —                                                 |
| 415 Unsupported Media Type | Missing or incorrect `Content-Type` header (must be `application/json`)                                  | —                                                 |
| 422 Unprocessable Entity   | Command was rejected by domain business rules at submit-time (synchronous rejection path)                | RFC 7807 ProblemDetails                           |
| 429 Too Many Requests      | Per-tenant rate limit exceeded                                                                           | RFC 7807 ProblemDetails with `Retry-After` header |
| 500 Internal Server Error  | Unhandled server exception (rare)                                                                        | RFC 7807 ProblemDetails                           |
| 503 Service Unavailable    | Processing or admission is unavailable, corrupt/colliding, or unsafe to migrate                          | RFC 9457 Problem Details with stable idempotency fields |

### Stable Idempotency Outcomes

The [error reference](./problems/index.md#idempotency-errors) lists the matching gateway pages and the machine-readable catalog. The table below defines the code, status, and client action for each outcome.

Every idempotency Problem Details response carries `code`, `category`, `retryable`, and, when applicable, `clientAction`. It contains only the current request correlation and support-safe metadata. The .NET client exposes these as typed `EventStoreGatewayException` properties; callers do not need to parse the extension bag.

| HTTP | `code` | `retryable` | `clientAction` | Meaning |
| ---- | ------ | ----------- | -------------- | ------- |
| 409 | `idempotency_conflict` | `false` | — | The live key is bound to a different trusted canonical intent. Use the original intent or a new key. |
| 409 | `idempotency_key_expired` | `false` | `refresh_state_then_submit_with_new_key` | The key remains consumed but its exact replay result expired. No `Retry-After` header is returned. |
| 409 | `idempotency_outcome_unknown` | `true` | `poll_status_then_retry` | Read-only aggregate reconciliation could not yet prove the original outcome. No new execution occurred. |
| 503 | `idempotency_admission_unavailable` | `true` | `retry_later` | Protected admission authority is temporarily unavailable. |
| 503 | `idempotency_reconciliation_unavailable` | `true` | `retry_later` | Read-only outcome reconciliation is temporarily unavailable. |
| 503 | `idempotency_admission_corrupt` | `false` | `contact_support` | Durable admission state cannot be interpreted safely. |
| 503 | `idempotency_key_collision` | `false` | `contact_support` | A partition digest did not match its independent verification tag. |
| 503 | `idempotency_unsafe_legacy_state` | `false` | `contact_support` | Legacy evidence cannot preserve consumed-key knowledge and the exact result safely. |
| 503 | `owner_admission_deferred` | `true` | `retry_later` | The owner could not establish current command authority. |
| 400 | `idempotency_admission_rejected` | `false` | `correct_request` | Correct the rejected command and submit a new key. |

An equivalent `pending` admission returns `202 Accepted` with the current request correlation and the first writer's stable execution `messageId`; it performs no additional domain work. A recoverable admission resumes only its persisted checkpoint under the existing fence.

### Owner command refusal

An EventStore operator can close command submission for an entire domain without
changing its command or query catalog. Set the following on **every EventStore
command-ingress replica** and restart those replicas. Use the exact lowercase
domain name. The value is a public machine-readable code, not display text.

```json
{
  "EventStore": {
    "OwnerCommandRefusals": {
      "Domains": {
        "chatbot": "canonical_execution_unavailable"
      }
    }
  }
}
```

The equivalent environment variable is
`EventStore__OwnerCommandRefusals__Domains__chatbot=canonical_execution_unavailable`.
Unlisted domains are unaffected. Apply this configuration before exposing a
closed domain's command routes. It cannot revoke commands already admitted by
another replica or stop recovery for earlier commits.

After normal authentication, authorization, validation and catalog admission,
the gateway returns HTTP 503 with Problem Details type
`https://hexalith.io/problems/owner-command-refused`, the configured `code`
and `reasonCode`, `retryable: false`, and `clientAction: "none"`. There is
no `Retry-After` or status location. In the .NET SDK, read these fields on
`EventStoreGatewayException`. Do not automatically retry this response.

The refusal precedes idempotency admission, actor dispatch, and projection
scheduling. It does not create, look up, replace, or return an execution
receipt through submission, even when the caller provides an existing
idempotency key. Stream and status reads retain their existing behavior. This
policy covers the human, workload, and bound-workload command submission routes
and replays that enter the same command pipeline. It is not a switch for
operator maintenance, internal actor callbacks, or the separate trusted-effect
protocol. An ordinary domain-service admission rejection still returns an
`IRejectionEvent` that can be persisted with a rejected outcome.

### Optimistic Concurrency Retry

EventStore retries state-store optimistic concurrency conflicts that occur before the `EventsStored` checkpoint is successfully committed. The retry limit is configured by `EventStore:CommandConcurrency:MaxPersistenceConflictRetries`; the default is `1`, meaning one automatic retry after the first conflicting commit attempt.

On each retry, the aggregate actor clears uncommitted state-manager changes, rehydrates the latest aggregate state, and invokes the domain service again. This lets domain logic observe the winning command's events before deciding whether the retried command should succeed, return `NoOp`, persist a domain rejection event, or still fail with a terminal concurrency conflict. EventStore does not retry conflicts after `EventsStored`, because the event sequence has already been committed and publication/terminal-status recovery must not re-persist events.

When the retry limit is exhausted, command status is recorded as `Rejected` with `failureReason: "ConcurrencyConflict"`, and the HTTP boundary returns `409 Conflict` with `Retry-After: 1`. For an opaque-key request, the deterministic failure is finalized as the exact replayable admission result under the current fence.

**Example 400 — validation error:**

```json
{
    "type": "https://tools.ietf.org/html/rfc9457#section-3",
    "title": "Command Validation Failed",
    "status": 400,
    "detail": "One or more validation errors occurred.",
    "instance": "/api/v1/commands",
    "errors": {
        "tenant": "Tenant cannot be empty"
    },
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "tenantId": null
}
```

> **Note:** `errors` is a `Dictionary<string, string>` with camelCase keys — see [Error Response Format](#error-response-format) for the canonical shape.

### Extensions

The `extensions` field carries optional metadata with the command. Extension values are sanitized for injection patterns at the API gateway layer. Values matching the injection regex (case-insensitive, alternation: `javascript:`, `on*=`, `<script`) are rejected with a `400` error — if you receive an unexpected validation error on extensions, check for these patterns in your values.

Defaults can be tuned via `EventStore:ExtensionMetadata` configuration (`MaxExtensionCount`, `MaxKeyLength`, `MaxValueLength`, `MaxTotalSizeBytes`). The validator runs first (as an ASP.NET action filter, before the action body) and is the broader first gate; the sanitizer runs second inside the action body and enforces the stricter defaults. Both gates must pass — a request that satisfies the validator's looser limits can still be rejected by the sanitizer.

## POST /api/v1/commands/validate

Perform a preflight authorization check for a command without enqueuing it for execution. This endpoint is useful for UI affordances such as disabling a command button before the user submits the full request.

### Request Body

| Field       | Type   | Required | Description                                                             |
| ----------- | ------ | -------- | ----------------------------------------------------------------------- |
| tenant      | string | Yes      | Tenant identifier to authorize against.                                 |
| domain      | string | Yes      | Target domain name, for example `counter` or `inventory`.               |
| commandType | string | Yes      | Command type name, for example `IncrementCounter`.                      |
| aggregateId | string | No       | Optional aggregate identifier for resource-scoped authorization checks. |

### Example

```bash
$ curl -X POST https://localhost:5001/api/v1/commands/validate \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{
    "tenant": "tenant-a",
    "domain": "counter",
    "commandType": "IncrementCounter",
    "aggregateId": "counter-1"
  }'
```

### Response — 200 OK

The endpoint always returns `200 OK` for an authenticated request, with the authorization result encoded in the response body:

```json
{
    "isAuthorized": true,
    "reason": null,
    "reasonCode": null
}
```

If authorization fails, `isAuthorized` is `false`; `reason` is safe human-readable detail and `reasonCode` is the stable machine-readable contract:

```json
{
    "isAuthorized": false,
    "reason": "RBAC check failed.",
    "reasonCode": "insufficient_permission"
}
```

### Error Responses

| Status                  | Condition                               | Body                                              |
| ----------------------- | --------------------------------------- | ------------------------------------------------- |
| 400 Bad Request         | Validation failure for the request body | RFC 7807 ProblemDetails with `errors` dictionary  |
| 401 Unauthorized        | Missing or invalid JWT token            | RFC 7807 ProblemDetails with `reasonCode`         |
| 403 Forbidden           | Tenant/RBAC authorization denied        | RFC 7807 ProblemDetails with `reasonCode`         |
| 429 Too Many Requests   | Per-tenant rate limit exceeded          | RFC 7807 ProblemDetails with `Retry-After` header |
| 503 Service Unavailable | Authorization dependencies unavailable  | RFC 7807 ProblemDetails with `reasonCode` and `Retry-After` |

Stable authorization reason codes are documented in [Forbidden](./problems/forbidden.md) and the [security model](../guides/security-model.md). Claims-based validators are local/dev/test fallback only; Tenants-backed runtime validation uses the configured tenant/RBAC validator adapters and fails closed when unavailable, stale, ambiguous, or malformed.

## GET /api/v1/commands/status/{messageId}

### Status Lookup Identity

The gateway reads one status key in one explicitly selected and authorized scope. A record is returned only when its retained `messageId` exactly matches the path value, including case. The gateway does not consult the correlation index, search other scopes, or use legacy records that do not retain the matching message ID.

Send a human bearer token and exactly one scope header, using the original submission scope:

- `X-Hexalith-Tenant: <tenant>` requires a grant for that tenant.
- `X-Hexalith-Scope: platform:tenants` requires `tenants:read` and only returns status for the `tenants` domain.
- `X-Hexalith-Scope: platform:global-administrators` requires `global-administrators:read` and only returns status for the `global-administrators` domain.

Missing, combined, repeated, or unauthorized scope headers and `tenant` or `tenantId` query selectors are rejected before a status read.

### Migrating Correlation-Based Pollers

Before upgrading, update clients that poll with a `correlationId` distinct from the accepted `messageId`. A valid correlation-only lookup now returns `404 command-status-not-found` instead of a legacy success or ambiguity response. A value shared by both IDs still works only because it is the exact retained message ID. Follow the `202 Accepted` response's `Location` when present. Otherwise, retain and use the accepted response's `messageId` and the original tenant or platform scope. Keep correlation IDs for tracing and support. If you have only a trace ID, recover the original receipt or contact support. Do not resubmit to recover status.

Even the original receipt cannot recover a status row that never retained a message ID. The gateway does not backfill those rows.

NFR12 classifies this as a breaking HTTP behavior and OpenAPI change, not a patch or an additive deprecation. Release requires an approved SemVer-major proposal and Story 3.18's compatibility inventory, baseline and consumer checks. The status route, v1 identifier grammar and response schema are unchanged. Replay retains its correlation lookup and ambiguity contract.

### Path Parameter

`messageId` — the exact message ID from the accepted response. The entire value must consist of 1–128 ASCII letters, digits, or hyphens with an alphanumeric first and last character.

### Example

```bash
$ curl "${EVENTSTORE_URL}/api/v1/commands/status/01HKQXYZ0000000000000000A1" \
  -H "Authorization: Bearer $TOKEN" \
  -H "X-Hexalith-Tenant: tenant-a"
```

### Response — 200 OK

| Field              | Type     | Description                                                                                                |
| ------------------ | -------- | ---------------------------------------------------------------------------------------------------------- |
| correlationId      | string   | The command's correlation ID.                                                                              |
| messageId          | string?  | Exact retained command identity. Always present in a successful gateway status GET.                       |
| tenantId           | string?  | Storage tenant of the matched record. Platform status returns `system`, which is not a request scope. Reuse the original `X-Hexalith-Scope` header. |
| status             | string   | One of: Received, Processing, EventsStored, EventsPublished, Completed, Rejected, PublishFailed, TimedOut. |
| statusCode         | integer  | Numeric enum value (0-7).                                                                                  |
| timestamp          | string   | ISO 8601 timestamp of last status update.                                                                  |
| aggregateId        | string?  | Populated when processing begins.                                                                          |
| domain             | string?  | Aggregate domain on actor-written processing and terminal status records, including rejections. Null on the initial `Received` status, on drain `PublishFailed` and exhaustion advisories, on legacy records, and on concurrency-conflict rejections written by the API or the submit handler. |
| eventCount         | integer? | Number of events produced, including positive counts on eventful `Rejected` outcomes and publication recovery. Null when not recorded; a positive count alone does not prove success.                                                         |
| committedEventSequence | integer? | Last aggregate event sequence durably committed by this command when an exact eventful range is verified. Null when proof is unavailable. |
| rejectionEventType | string?  | Domain rejection event type when recorded, including `Rejected` outcomes and `PublishFailed` while publishing an eventful rejection. May be null on infrastructure rejection or drain-written advisories.                                                          |
| failureReason      | string?  | Failure detail when recorded, including publication failures and `Rejected` concurrency conflicts (`ConcurrencyConflict`). Ordinary domain rejections may leave this null; inspect `rejectionEventType` separately.                                                             |
| timeoutDuration    | string?  | ISO 8601 duration format, e.g., `"PT30S"` (TimedOut status only). Produced by `XmlConvert.ToString(TimeSpan)`. |
| retryable          | boolean? | Advisory publication recovery disposition: `true` means an automatic drain retry is armed or durable recovery is tracked for later reminder re-arm; `false` reports no further automatic publication retry; null means unrecorded or unknown, including legacy records. Null does not establish permanent failure. |
| recoveryReasonCode | string?  | Bounded recovery reason, such as `drain_publish_failed` or `drain_attempts_exhausted`; null when not recorded. See [Drain Failure Reason Codes](../operations/drain-failure-reason-codes.md). |
| drainAttemptCount  | integer? | Recorded drain attempts executed for the persisted range, including the succeeding attempt when drain completes; may be zero before the first drain attempt, or null when not recorded. |

`retryable`, `recoveryReasonCode` and `drainAttemptCount` are optional advisory fields. They describe recovery of the existing command, not permission to submit a new mutation. A `PublishFailed` response with `retryable: true` can later recover; continue observing that command under a bounded client polling policy. The status endpoint advertises `Retry-After: 1` for `PublishFailed` only when `retryable` is explicitly `true`, indicating armed recovery. False and null do not advertise a polling interval; null is unknown. Recovery tracking does not promise that a retry will occur by a deadline. A null recovery field is unknown, not a permanent-failure signal; ordinary new records can also leave these fields null.

`committedEventSequence` and `domain` are optional fields. The sequence is null for a no-op, a rejection, a legacy status, or a recovery whose command-specific range cannot be verified. Publication recovery reports the sequence when the persisted envelopes match the drain record's command causation, including a stale-checkpoint handoff that carries that causation on the drain record. A drain record written before that field existed can still report the sequence when its recoverable idempotency record supplies the same verified causation. Actor-written processing and terminal records retain the command domain even when they reject or cannot provide sequence proof. The first `Received` status and drain publication-failure or exhaustion advisories omit `domain`, as do legacy records and concurrency-conflict rejections written by the API or the submit handler. A consumer must verify the command identity and aggregate scope before using the sequence as projection evidence; an aggregate's current head is not command-specific proof.

Committed `Completed`/domain-`Rejected` actor completion and successful publication drain save an actor-owned advisory repair intent with terminal cleanup. If the status write fails or the process crashes after that commit, a separate reminder retries the exact persisted terminal record. Exact aggregate duplicates may repair a matching pending intent while returning the original cached result. Already repaired duplicates keep the existing status; opaque-key admission replay remains mutation-free. Repair preserves the original command range and timestamp and never substitutes the aggregate head. Status remains advisory, with the existing TTL and optional proof fields.

Before command resume, stale-checkpoint handoff or reminder publication, EventStore verifies persisted command identity, actor scope, range/count and every envelope's sequence, scope, correlation and causation. Unverifiable evidence produces zero publication and remains retained; direct resume returns `command_identity_conflict`. Missing legacy evidence cannot authorize publication. Transient state-store read failures retain evidence and follow the existing retry path; cancellation propagates. Restore/reconcile exact evidence through the separately authorized recovery procedure, then retry the original command or reminder. See the [owning command recovery contract](../architecture/command-recovery-integrity.md) and [recovery procedure](../guides/disaster-recovery.md#unverifiable-command-recovery-evidence).

**Example — completed command:**

```json
{
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "messageId": "01HKQXYZ0000000000000000A1",
    "tenantId": "tenant-a",
    "status": "Completed",
    "statusCode": 4,
    "timestamp": "2026-03-01T10:30:00.000Z",
    "aggregateId": "counter-1",
    "domain": "counter",
    "eventCount": 1,
    "committedEventSequence": 8,
    "rejectionEventType": null,
    "failureReason": null,
    "timeoutDuration": null
}
```

**Example — rejected command:**

```json
{
    "correlationId": "b2c3d4e5-f6a7-8901-bcde-f12345678901",
    "messageId": "01HKQXYZ0000000000000000B2",
    "tenantId": "tenant-a",
    "status": "Rejected",
    "statusCode": 5,
    "timestamp": "2026-03-01T10:31:00.000Z",
    "aggregateId": "counter-1",
    "domain": "counter",
    "eventCount": null,
    "committedEventSequence": null,
    "rejectionEventType": "CounterAlreadyAtZero",
    "failureReason": null,
    "timeoutDuration": null
}
```

### Status Lifecycle

Poll `/api/v1/commands/status/{messageId}` at the interval indicated by the `Retry-After` response header (typically 1 second) while in flight. The terminal classifications below describe the status enum; for `PublishFailed`, also inspect the optional recovery fields and polling policy above.

1. **Received** (0) — Command accepted by API, queued for processing
2. **Processing** (1) — Actor activated, domain service invocation started
3. **EventsStored** (2) — Events persisted to state store
4. **EventsPublished** (3) — Events published to pub/sub topic
5. **Completed** (4) — Terminal success — events stored and published
6. **Rejected** (5) — Terminal — domain rejected the command (business rule violation)
7. **PublishFailed** (6) — Terminal enum classification — events stored but pub/sub delivery failed; continue bounded observation when `retryable: true` advertises `Retry-After`
8. **TimedOut** (7) — Terminal — processing exceeded configured timeout

Terminal states: Completed, Rejected, PublishFailed, TimedOut. See [Command Lifecycle](../concepts/command-lifecycle.md) for the full processing pipeline explanation.

### Error Responses

| Status                | Condition                                                       | Body                                              |
| --------------------- | --------------------------------------------------------------- | ------------------------------------------------- |
| 400 Bad Request       | Message ID has invalid syntax                                   | RFC 7807 ProblemDetails                           |
| 401 Unauthorized      | Missing or invalid JWT token                                    | —                                                 |
| 403 Forbidden         | Explicit scope is missing, invalid, or unauthorized            | RFC 7807 ProblemDetails                           |
| 404 Not Found         | No exact retained message ID in the selected authorized scope  | RFC 7807 [command-status-not-found](./problems/command-status-not-found.md) |
| 429 Too Many Requests | Per-tenant rate limit exceeded                                  | RFC 7807 ProblemDetails with `Retry-After` header |

> **Note:** A `404` does not reveal whether the command exists outside the selected authorized scope.

## POST /api/v1/commands/replay/{correlationId}

Replay a previously failed command. Only commands in terminal failure states (Rejected, PublishFailed, TimedOut) can be replayed.

Send a human bearer token and one explicitly authorized tenant or platform scope using the [same scope headers as status polling](#status-lookup-identity). Replay does not search other scopes.

### Path Parameter

`correlationId` — the route parameter retains its historical name, but supply the original command's `messageId` when available. Replay first checks for an exact retained message ID in the selected scope. If it finds no exact match, it consults the correlation index for that scope. An ambiguous index returns `409 Conflict` without falling back. If the index yields no archive in the selected scope, replay can still use a legacy archive row under the requested key. This correlation compatibility applies to replay only. The entire lookup value must consist of 1–128 ASCII letters, digits, or hyphens with an alphanumeric first and last character.

### Example

```bash
$ curl -X POST https://localhost:5001/api/v1/commands/replay/01HKQXYZ0000000000000000A1 \
  -H "Authorization: Bearer $TOKEN" \
  -H "X-Hexalith-Tenant: tenant-a" \
  -H "Content-Type: application/json"
```

### Response — 202 Accepted

`202 Accepted` means the replayed command was received and queued for asynchronous processing. It does NOT mean the replay succeeded. Poll the status endpoint using the **new** `messageId` returned in the response and the same scope header.

The response includes a `Location` header pointing to the status endpoint for the new `messageId`, and a `Retry-After: 1` header.

| Field                  | Type    | Description                                                                                                                |
| ---------------------- | ------- | -------------------------------------------------------------------------------------------------------------------------- |
| correlationId          | string  | **New** correlation ID generated for tracing the replayed command.                                                         |
| messageId              | string? | **New** replayed command identity. Use this ID or the `Location` header for status polling.                                 |
| originalMessageId      | string? | Original command identity when retained in the archive.                                                                    |
| isReplay               | boolean | Always `true`.                                                                                                             |
| previousStatus         | string  | Status before replay (Rejected, PublishFailed, or TimedOut). Always populated on a `202` response.                         |
| originalCorrelationId  | string  | Retained tracing correlation of the original command; may differ from the requested message ID. Falls back to the requested identifier when the archive lacks a correlation ID.     |

**Example response:**

```json
{
    "correlationId": "c3d4e5f6-a7b8-9012-cdef-123456789012",
    "messageId": "01HKQXYZ0000000000000000D4",
    "isReplay": true,
    "previousStatus": "Rejected",
    "originalCorrelationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "originalMessageId": "01HKQXYZ0000000000000000A1"
}
```

### Error Responses

| Status                     | Condition                                                                         | Body                                              |
| -------------------------- | --------------------------------------------------------------------------------- | ------------------------------------------------- |
| 400 Bad Request            | Message or correlation identifier has invalid syntax                                             | RFC 7807 ProblemDetails                           |
| 401 Unauthorized           | Missing or invalid JWT token                                                      | —                                                 |
| 403 Forbidden              | Explicit scope is missing, invalid, or unauthorized                              | RFC 7807 ProblemDetails                           |
| 404 Not Found              | Command not found or archive expired                                              | RFC 7807 ProblemDetails                           |
| 409 Conflict               | Correlation index is ambiguous in the selected scope, or command is not replayable (Completed, still in-flight, or status expired) | RFC 7807 ProblemDetails                           |
| 413 Payload Too Large      | Request body exceeds 1 MB limit                                                   | —                                                 |
| 415 Unsupported Media Type | Missing or incorrect `Content-Type` header (must be `application/json`)           | —                                                 |
| 429 Too Many Requests      | Per-tenant rate limit exceeded                                                    | RFC 7807 ProblemDetails with `Retry-After` header |
| 500 Internal Server Error  | Unhandled server exception (rare)                                                 | RFC 7807 ProblemDetails                           |

> **Note:** A `404` does not reveal whether the command exists outside the selected authorized scope.

## Command Status Lifecycle

All commands progress through 8 possible states:

| Status          | Code | Description                                           | Terminal                  |
| --------------- | ---- | ----------------------------------------------------- | ------------------------- |
| Received        | 0    | Command accepted by API, queued for processing        | No                        |
| Processing      | 1    | Actor activated, domain service invocation started    | No                        |
| EventsStored    | 2    | Events persisted to state store                       | No                        |
| EventsPublished | 3    | Events published to pub/sub topic                     | No                        |
| Completed       | 4    | Events stored and published successfully              | Yes (success)             |
| Rejected        | 5    | Domain rejected the command (business rule violation) | Yes (failure, replayable) |
| PublishFailed   | 6    | Events stored but pub/sub delivery failed             | Yes (failure, replayable) |
| TimedOut        | 7    | Processing exceeded configured timeout                | Yes (failure, replayable) |

**Terminal states:** Completed, Rejected, PublishFailed, TimedOut.

**Replayable states:** Rejected, PublishFailed, TimedOut (all terminal failures).

Poll the status endpoint at the interval indicated by the `Retry-After` response header (typically 1 second) while in flight. For `PublishFailed`, the enum classification does not establish permanent failure: consult the optional recovery fields and [record-aware polling policy](#response--200-ok-1) before stopping observation or considering replay.

For the full processing pipeline explanation, see [Command Lifecycle](../concepts/command-lifecycle.md).

## Rate Limiting

All endpoints are subject to per-tenant sliding window rate limiting.

**Default configuration:** 100 requests per 60-second window per tenant.

When the rate limit is exceeded, the API returns `429 Too Many Requests` with an RFC 7807 ProblemDetails body and a `Retry-After` header indicating how long to wait before retrying.

Health and readiness endpoints (`/health`, `/alive`, `/ready`) are excluded from rate limiting. These endpoints are not part of the Command API surface — they exist for infrastructure health checks only.

## Error Response Format

Application error responses use the [RFC 9457 Problem Details](https://www.rfc-editor.org/rfc/rfc9457.html) format:

```json
{
    "type": "https://tools.ietf.org/html/rfc9457#section-3",
    "title": "...",
    "status": 400,
    "detail": "...",
    "instance": "/api/v1/commands",
    "correlationId": "...",
    "tenantId": "..."
}
```

**Validation errors** (400) include an `errors` field — a dictionary mapping **camelCase** field names to a single human-readable message per field. When a field has multiple errors, the messages are joined with `"; "`:

```json
{
    "type": "https://tools.ietf.org/html/rfc9457#section-3",
    "title": "Command Validation Failed",
    "status": 400,
    "detail": "One or more validation errors occurred.",
    "instance": "/api/v1/commands",
    "errors": {
        "tenant": "Tenant cannot be empty",
        "domain": "Domain must contain only lowercase alphanumeric characters and hyphens; Domain cannot exceed 64 characters"
    },
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "tenantId": null
}
```

> **Note on shape:** `errors` is a `Dictionary<string, string>` (single message per field, not an array). Field keys are camelCase, matching the request body property casing. Deserialize as `Dictionary<string, string>` — not `Dictionary<string, string[]>`.
>
> Stable gateway Problem Details extension names include `correlationId`, `tenantId`, `errors`, `reason`, `retryAfter`, `code`, `category`, `retryable`, and `clientAction`. The .NET gateway client exposes the idempotency fields as typed `EventStoreGatewayException` properties and preserves unknown extensions for diagnostics.
>
> **Note on 413/415:** `413 Payload Too Large` and `415 Unsupported Media Type` are returned by the ASP.NET Core framework before the application runs — these are raw HTTP responses, not RFC 7807 ProblemDetails.

## Complete Flow Example

A quick-reference recipe showing end-to-end command submission and status polling. See the [Quickstart](../getting-started/quickstart.md) for the full guided walkthrough.

**Step 1 — Supply the endpoint and caller-owned token:**

```bash
$ EVENTSTORE_URL=$(aspire describe --format Json --non-interactive --nologo --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj | jq -r '.resources[] | select(.displayName=="eventstore") | .urls[] | select(.name=="https") | .url' | head -n1)
$ TOKEN="${CALLER_SUPPLIED_ACCESS_TOKEN}"
```

**Step 2 — Submit command:**

```bash
$ curl -X POST "${EVENTSTORE_URL}/api/v1/commands" \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"messageId":"01HKQXYZ0000000000000000F6","tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","commandType":"IncrementCounter","payload":{}}'
```

```json
{ "correlationId": "01HKQXYZ0000000000000000F6", "messageId": "01HKQXYZ0000000000000000F6" }
```

**Step 3 — Poll status:**

```bash
$ curl "${EVENTSTORE_URL}/api/v1/commands/status/01HKQXYZ0000000000000000F6" \
  -H "Authorization: Bearer $TOKEN" \
  -H "X-Hexalith-Tenant: tenant-a"
```

**Step 4 — Observe terminal status:**

```json
{
    "correlationId": "01HKQXYZ0000000000000000F6",
    "messageId": "01HKQXYZ0000000000000000F6",
    "tenantId": "tenant-a",
    "status": "Completed",
    "statusCode": 4,
    "timestamp": "2026-03-01T10:30:00.000Z",
    "aggregateId": "counter-1",
    "domain": "counter",
    "eventCount": 1,
    "committedEventSequence": 1
}
```

## Next Steps

### OQ8 consumption status

Story 4.15 recorded the reviewed source-only OQ8 handoff for EventStore source commit `5e8f175b2ced4715f7c6f765386812cc1001dbb4`; the [Story 4.15 spec](../../_bmad-output/implementation-artifacts/spec-4-15-oq8-platform-closure-and-handoff.md) keeps that record. The handoff grants no release approval, Folders final closure, package or registry authority, deployment authority, runtime-pin authority, consumer-migration authority, external-repository authority, or final-consumer authority. Consumers obtain the approved design bytes from Folders; current behaviour is proven by this repository's tests and CI.

**Next:** [Query & Projection API Reference](query-api.md) — query execution, ETag validation, and real-time projection refresh

**Related:** [NuGet Packages Guide](nuget-packages.md), [Command Lifecycle](../concepts/command-lifecycle.md), [Event Envelope](../concepts/event-envelope.md), [Architecture Overview](../concepts/architecture-overview.md)
