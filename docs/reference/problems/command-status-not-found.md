[<- Back to Error Reference](./index.md)

# Command Status Not Found

**HTTP Status:** 404 Not Found
**Problem Type:** `https://hexalith.io/problems/command-status-not-found`

## What Happened

The gateway could not find a status record whose retained `messageId` matched the request exactly in the selected authorized scope. A correlation ID is not a status lookup key. The `correlationId` in the problem response identifies this HTTP request for troubleshooting.

## Common Causes

- A correlation ID was used instead of the accepted message ID, or the message ID contains a typo or case mismatch
- The command was never submitted (the original submission may have failed before being recorded)
- The command belongs to a different tenant, platform scope, or environment
- Status records have been purged (if retention policies are configured)
- A legacy record does not retain the matching message ID

## Example

### Request

```http
GET /api/v1/commands/status/01ARZ3NDEKTSV4RRFFQ69G5FAV HTTP/1.1
Host: localhost:7275
Authorization: Bearer <your-jwt-token>
X-Hexalith-Tenant: tenant-a
X-Correlation-ID: status-check-42
```

### Response

```http
HTTP/1.1 404 Not Found
Content-Type: application/problem+json
X-Correlation-ID: status-check-42

{
    "type": "https://hexalith.io/problems/command-status-not-found",
    "title": "Not Found",
    "status": 404,
    "detail": "No command status found for message ID '01ARZ3NDEKTSV4RRFFQ69G5FAV' in the selected scope.",
    "instance": "/api/v1/commands/status/01ARZ3NDEKTSV4RRFFQ69G5FAV",
    "correlationId": "status-check-42"
}
```

## How to Fix

1. Confirm the submission returned `202 Accepted`. Follow the `Location` header when present, or use the accepted command’s exact `messageId` in the status URL.
2. Send the lookup to the original environment with the authorized tenant or platform scope used for submission.
3. If the command was accepted and the ID and scope match, check the configured status retention period.
4. If you have only a correlation ID, recover the original receipt or contact support. Do not resubmit to recover status.

## Related

- [Error Reference Index](./index.md)
- [bad-request](./bad-request.md) -- for a malformed status identifier
- [not-found](./not-found.md) -- for query endpoint resource lookups
