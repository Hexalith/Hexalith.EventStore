[<- Back to Error Reference](./index.md)

# Not Implemented

**HTTP Status:** 501 Not Implemented
**Problem Type:** `https://hexalith.io/problems/not-implemented`

## What Happened

The query endpoint you are trying to use is not available. The server recognized the request but does not support the functionality required to fulfill it.

## Common Causes

- The query type is not registered in the current service configuration
- The feature is planned but not yet implemented in this version
- A typo in the query type name

## Example

### Request

```http
GET /api/v1/queries/UnsupportedQueryType HTTP/1.1
Host: localhost:7275
Authorization: Bearer <your-jwt-token>
```

### Response

```http
HTTP/1.1 501 Not Implemented
Content-Type: application/problem+json

{
    "type": "https://hexalith.io/problems/not-implemented",
    "title": "Not Implemented",
    "status": 501,
    "detail": "The query type 'UnsupportedQueryType' is not implemented.",
    "instance": "/api/v1/queries/UnsupportedQueryType",
    "correlationId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890"
}
```

## How to Fix

1. Verify the query type name is spelled correctly.
2. Check the API documentation for supported query types.
3. If the query type should be available, confirm the domain service that provides it is registered and running.

## Admin API Deferred Operations

Retained deferred Admin API routes also return `501 Not Implemented` with this problem type after
authentication (`401`), authorization and canonical tenant scoping (`403`), request-size checks (`413`),
and bounded input validation (`400`) pass. Deferred requests perform zero EventStore, DAPR, broker,
audit, or background-job side effects.

### Admin API Deferred Example

```http
HTTP/1.1 501 Not Implemented
Content-Type: application/problem+json
X-Correlation-ID: 01J8Z9Y0X1W2V3T4S5R6Q7P8N9

{
    "type": "https://hexalith.io/problems/not-implemented",
    "title": "Not Implemented",
    "status": 501,
    "detail": "Unavailable in this release.",
    "instance": "/api/v1/admin/backups/tenant-a",
    "correlationId": "01J8Z9Y0X1W2V3T4S5R6Q7P8N9",
    "reasonCode": "operation-deferred",
    "capabilityId": "backup-create",
    "trackingArtifact": "NFR15",
    "trackingStory": "7.22"
}
```

DAPR health history is platform-wide. The caller must supply `X-Hexalith-Scope: platform:eventstore-admin`
and have the `admin:read` permission. A tenant selector or missing platform scope results in `403`
before disclosure. When DAPR health history collection is disabled (`AdminServer:HealthHistoryEnabled = false`),
`GET /api/v1/admin/health/dapr/history` returns the same contract with
`"reasonCode": "health-history-disabled"` and `"capabilityId": "health-history"`.

## Related

- [Error Reference Index](./index.md)
- [not-found](./not-found.md) -- for resources that exist but were not found
