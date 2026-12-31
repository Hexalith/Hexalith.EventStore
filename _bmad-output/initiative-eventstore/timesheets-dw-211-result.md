---
title: "Preserve the HTTP status on EventStore submit failures"
ticket: ""
source: "Hexalith.Timesheets/_bmad-output/initiative-timesheets/deferred-work.md#dw-211-preserve-authoritative-http-status-on-eventstore-submit-exceptions"
status: built
interactive: true
review: medium
baseline_revision: "7790b3606e44b853e657155bbe679669b994816d"
---

# Timesheets DW-211

Use the Timesheets EventStore pin `7f5f4b8bba32abc8aa92a060e3b0afdb8591edea` with the supplied `Timesheets-DW-211.patch` for local verification.
The patched [gateway client](../../src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs#L942) has Git blob `df334f3cd7264070d0fe414f0e021de6a2535489`.
Neither the pin alone nor the unmodified EventStore tag `v8.2.1` contains the fix. No package was published.

## Verification & AC Proof

The [workload submission theory](../../tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayWorkloadClientTests.cs#L19) exercises the real SDK with controlled HTTP responses.
Before the fix, seven of the first twelve cases failed. A separate loopback test reproduced a decoding exception on a lone surrogate.
The final run passed all 14 cases through each of the ordinary, workload and bound workload methods over loopback HTTP.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| HTTP 503 with body 403 | EventStoreGatewayClient.cs:998 | Workload theory, line 21 | Status 503 without retry hints |
| HTTP 403 with body 503 | EventStoreGatewayClient.cs:998 | Workload theory, line 22 | Status 403 without retry hints |
| Matching statuses | EventStoreGatewayClient.cs:998 | Workload theory, lines 23–24 | Both codes and retry flags preserved |
| Retry hints | EventStoreGatewayClient.cs:955,970–975 | Workload theory, lines 25–27 | Nonblank body guidance wins. Blank guidance leaves the header intact. |
| Missing bodies | EventStoreGatewayClient.cs:959 | Workload theory, lines 28–29 | Absent and empty bodies retain HTTP metadata |
| Malformed bodies | EventStoreGatewayClient.cs:963–994 | Workload theory, lines 27,30–34 | String status, truncated JSON, invalid Unicode, null and array roots retain the HTTP status and available retry hints |
| Prompt definitive refusal and opaque responses | EventStoreGatewayClient.cs:998 | Timesheets HTTP refusal tests | Issue, confirm and adjust returned opaque 403 without additional polling on HTTP 403 with body 503 |
| Bounded observation on uncertainty | EventStoreGatewayClient.cs:998 | Timesheets submission deadline tests | HTTP 503 with body 403 kept the original 40 ms simulated deadline for all three operations |

Run `bash /path/to/verify-dw211.sh` from the Timesheets root with the supplied patch beside the script.
The Timesheets probe used a disposable copy of `fcd1ae6771a53a8b0476115c8fb625645567e70b` with the patched SDK.
It added six temporary cases alongside existing controls. All 176 submission service cases and six HTTP refusal cases passed.
The Timesheets checkout, staging hold and deployment gates remain unchanged.

### EventStore checks

Used .NET SDK `11.0.101` in a disposable checkout with local project references.

```bash
dotnet build tests/Hexalith.EventStore.Client.Tests -c Debug -p:UseHexalithProjectReferences=true
dotnet tests/Hexalith.EventStore.Client.Tests/bin/Debug/net11.0/Hexalith.EventStore.Client.Tests.dll
for area in Contracts Sample Testing; do
    dotnet test --project "tests/Hexalith.EventStore.${area}.Tests" -c Debug -p:UseHexalithProjectReferences=true
done
```

The build had zero warnings and zero errors. Client passed 2,771, Contracts passed 1,938, Sample passed 271 and Testing passed 349.
No tests failed. Four opt-in tests were **NOT VERIFIED**. Two recovery cases require isolated Dapr endpoints and two package contract tests require a release package inventory.
The local AppHost started and stopped. The loopback server supplied the controlled error responses.

## Review

An independent medium two-pass review identified a deferred string decoding failure.
The parser now reads retry hints first and handles malformed strings during JSON extraction.
The reviewer rechecked the change and found no remaining issues.
