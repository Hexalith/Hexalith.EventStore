---
title: "Generated REST platform authorization responses"
ticket: ""
source: "Hexalith.Tenants/_bmad-output/backlog/story-supply-the-matching-tenants-rest-reader-result.md (Backlog/5 REQ-04)"
status: built
interactive: true
review: medium
baseline_revision: "276203bd33c802bca56b32e876f7a205f218894b"
verification_base: "99f477ce6bfe9d0038213d09cf5f60a0da9eadcc"
reader_handoff: withheld
---

# Generated REST platform authorization responses

**The Tenants handoff remains withheld.** The [filter fix](https://github.com/Hexalith/Hexalith.EventStore/commit/d922549b93bdb2e518068e68858523228886f1dd) and [Development catalog correction](https://github.com/Hexalith/Hexalith.EventStore/commit/99f477ce6bfe9d0038213d09cf5f60a0da9eadcc) are on `main`. These checks do not establish publication, bootstrap readiness or replacement cohort approval.

The [8.1.0 filter](https://github.com/Hexalith/Hexalith.EventStore/blob/9a7bdde3d0a35aca1f08101754628cdf54eaeacf/src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L304-L313) returned false for a platform mismatch without flagging a caller denial. The [generated action](../../src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs#L1067-L1075) stopped before dispatch and returned its default 503. Both files matched the tag at the baseline revision.

The [filter](../../src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L302-L335) now checks the compiled declaration digest, command admission or query projection before classifying a denial. It uses the existing per-request refusal flag to [return 403](../../src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L172-L189). Keeping the emitter unchanged preserves its 503 fallback when hosting validation is absent. The permission comparison still requires exactly one ordinal match after human claim normalization.

## Verification & AC Proof

The [HTTP tests](../../tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.PlatformAdmission.cs#L21-L125) compile query and command controllers and send requests to loopback Kestrel. They use the SDK bearer policy, synthetic signed claims, the real filter and a sealed schema-three catalog. A substitute supplies the lease and a fake gateway counts calls. No live identities, credentials, roster contents or response bodies are recorded.

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| REQ-04 · missing permission | [Filter](../../src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L319-L329) | Generated GET and POST without the required grant | 403, zero dispatches. A wrong read permission and case-mismatched read and command permissions also returned 403. |
| REQ-04 · wrong valid platform scope | [Filter](../../src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L320) | GET and POST with the right permission and another canonical namespace | 403, zero dispatches. Malformed scope returned 400 on both paths. |
| Unauthenticated | [Controller policy](../../src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs#L231) | Anonymous GET | 401, zero dispatches. |
| Availability | [Catalog lease](../../src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L151-L167), [digest](../../src/Hexalith.EventStore.ServiceDefaults/Routing/GeneratedRouteCatalogFilter.cs#L308), [gateway mapping](../../src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs#L997-L1007) | Unavailable authority, changed catalog permission, gateway unavailable | GET and POST returned 503 for catalog drift and unavailable authority, even when the POST lacked permission during the outage. Only the authorized GET to the unavailable gateway dispatched once. |
| Authorized requests | [Query](../../src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs#L337), [command](../../src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs#L280) | Authorized GET and synthetic POST | 200 with the synthetic marker and 202 respectively, one dispatch each. Identical permission values normalized to one grant. |
| No disclosure or unauthorized dispatch | [Read assertions](../../tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.PlatformAdmission.cs#L80-L91), [command assertions](../../tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.PlatformAdmission.cs#L116-L124) | Denied requests including a missing caller surface | Zero gateway calls. All refused reads excluded the synthetic marker. The 403 bodies also excluded the required scope and permission. |

## Verification on main

The 15 original HTTP cases passed on the verification base. Four new POST cases cover permission casing, malformed scope, unavailable authority and a catalog permission that differs from the compiled declaration. Each refused command checks for zero dispatches. Each 403 response also excludes the required permission and namespace.

In a disposable copy of that base with the expanded tests, replacing only the filter with its pre-fix version reproduced seven incorrect 503 responses (four GET and three POST, exit 1). The fixed filter passed all 19 cases (exit 0). Both runs used the Debug build and `GeneratedPlatform*` method selection below.

The individual Debug project checks below passed 377 generator tests (including the 19 HTTP cases), 274 ServiceDefaults tests and 77 server routing tests with no skips. All three builds completed without warnings.

## Original verification

- In a disposable `git archive v8.1.0` source tree, overlaid only the test project changes. Ran `dotnet build tests/Hexalith.EventStore.RestApi.Generators.Tests -c Debug -m:2 -v:q` and the built test DLL with `-method "Hexalith.EventStore.RestApi.Generators.Tests.RestApiGeneratedControllerErrorSemanticsTests.GeneratedPlatform*"`. Six of 15 cases returned 503 instead of 403 (four reads and two commands, exit 1). Replacing only the filter and repeating the checks passed all 15 (exit 0). The initial eight-case fixture also reproduced three read failures on unmodified EventStore HEAD.
- Ran the following project checks individually through `run-with-temp` with .NET SDK 11.0.101. Each used `dotnet build "tests/$p" -c Debug -m:3 --artifacts-path "$TMPDIR/out" -v:q -p:UseHexalithProjectReferences=true` then `dotnet "$TMPDIR/out/bin/$p/debug/$p.dll"`. The scratch root linked the repository solution and deploy inputs for fixture discovery. All checks exited 0 with no skips.
- `Hexalith.EventStore.RestApi.Generators.Tests` passed 373 of 373 including the 15 HTTP cases. `Hexalith.EventStore.ServiceDefaults.Tests` passed 274 of 274.
- `Hexalith.EventStore.Server.Tests` passed 77 of 77 using `-class` for `GeneratedCatalogScopePreflightTests`, `GeneratedCatalogDeclarationTests`, `CatalogGeneratedMvcTests` and `RouteCatalogV3IngressTests` under `Hexalith.EventStore.Server.Tests.Routing`. MSBuild retried one locked DLL copy successfully (MSB3026).

**NOT VERIFIED** — The full AppHost, hosted images, live Dapr gateway, authority replay and Tenants Backlog/9 and Backlog/5 acceptance remain outside this run. The AppHost supplies a bootstrap identity in run mode, so verification used isolated generated HTTP hosts. The existing handoff requires a normally published SDK, an approved replacement cohort, a matching Tenants build and renewed verification.

## Review

An independent medium two-pass code review found no issues in the filter, generator tests, authentication fixture or project references. It covered both generated entry points, claim normalization, scope and surface checks, catalog validation and the REQ-04 evidence. The reviewer inspected the code and reported results without repeating the tests. No findings were rejected.
