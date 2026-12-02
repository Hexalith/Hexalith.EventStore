[<- Back to Error Reference](./index.md)

# Ambiguous Command Correlation

**HTTP Status:** 409 Conflict  
**Problem Type:** `https://hexalith.io/problems/command-correlation-ambiguous`

## What Happened

Replay uses one explicitly authorized tenant or platform scope. It first checks
for an exact retained message ID and then consults the correlation index in that
scope. If the index is ambiguous, replay returns this error and does not fall back
to a legacy archive row. When the index yields no matching archive, a legacy row
under the requested key may still be used. The response does not list matching
command, aggregate or tenant identities. Command status GET does not perform
correlation lookup.

## Example

```http
HTTP/1.1 409 Conflict
Content-Type: application/problem+json

{
    "type": "https://hexalith.io/problems/command-correlation-ambiguous",
    "title": "Ambiguous Command Correlation",
    "status": 409,
    "detail": "The correlation identifier maps to multiple commands. Replay using the command MessageId.",
    "instance": "/api/v1/commands/replay/01ARZ3NDEKTSV4RRFFQ69G5FAV",
    "correlationId": "01ARZ3NDEKTSV4RRFFQ69G5FAW"
}
```

## How to Fix

1. Use the exact message ID returned by the original submission with its
   original authorized scope.
2. If you cannot recover the original message ID, contact support. Repeating the same request
   cannot disambiguate it. Do not infer command success or submit the
   business command again merely because replay returned 409. Give support
   the response `correlationId`, which identifies this replay request for diagnostics.
   It can differ from the command message ID or correlation identifier in the URL.

See the [command replay lookup rules](../command-api.md#post-apiv1commandsreplaycorrelationid).
