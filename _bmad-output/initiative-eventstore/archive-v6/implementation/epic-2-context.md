# Epic 2 Context: API and UI Developers Get Safe Integration Surfaces

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

Developers can expose typed external REST APIs and build interactive clients through supported gateway contracts. The integration surfaces preserve tenant scoping, command-status identity, query metadata and privacy, and authoritative projection evidence without duplicating host responsibilities.

## Stories

- Story 2.1: REST Contract Seam for Command and Query Messages
- Story 2.2: REST API Generator Discovery and Controller Emission
- Story 2.3: Sample External API Host Proof
- Story 2.4: Tenants REST Contract Metadata and Routes
- Story 2.5: Dedicated External Tenants API Host
- Story 2.6: Tenants UI Client-Library Alignment and UX Evidence
- Story 2.7: Pre-Authorization Registration and Provenance Correction
- Story 2.8: Scoped Metadata-Rich Projection Notifications
- Story 2.9: Generated Command-Status Location Policy
- Story 2.10: Outbound DAPR Routing-Header Ownership
- Story 2.11: Query Provenance Consumption in Generated REST and Tenants
- Story 2.12: Tenants Runtime Identity Adoption and Package-Mode Validation
- Story 2.13: Dapr Notification Distribution Qualification
- Story 2.14: Canonical Tenant Boundary In Generated Controllers And The Tenants Host
- Story 2.15: MessageId-Only Command-Status Identity
- Story 2.16: Bounded SignalR Detail Metadata
- Story 2.17: Generated-Code And Source-Generator Build Quality
- Story 2.18: Bind Conditional Queries To The Returned Representation
- Story 2.19: Classify And Redact Query Adapter Failures
- Story 2.20: Retire Gateway Command-Status Correlation Fallback

## Requirements & Constraints

- **Host boundaries.** Only dedicated external API hosts emit OpenAPI-visible typed controllers. They delegate through `IEventStoreGatewayClient`. Interactive UI hosts consume client libraries directly and do not expose per-message controllers.
- **Tenant scope.** Canonicalize request tenants and grants through the shared Contracts boundary before routing or state access. Lowercase without trimming, enforce the 1–64 ASCII alphanumeric/interior-hyphen grammar, and fail closed for absent, duplicate, conflicting, invalid, unauthorized, or reserved `system` scopes. A cataloged platform namespace has its own credential/permission checks and rejects a supplied tenant. Grants authorize but never select scope.
- **Command status.** Accepted submissions keep `202` and `Retry-After: 1`. Emit an absolute gateway-authoritative `Location` only with a trusted base and a `MessageId` valid under the endpoint's declared grammar. Otherwise omit the link. Caller input cannot select the grammar. Endpoint-wide conformance additionally requires the gateway GET to resolve by `MessageId` only under the owner decision in OR21.
- **Conditional queries and errors.** After authorization and routing, return `304` only for a matching eligible strong tag bound by the producer to the selected representation. Untagged reads return `200` with no tag and preserve independent provenance and paging. Never substitute a later projection token. Query failures use documented reason codes, an exact allowlist for legacy sentinels, and generic safe details for unknowns with a correlation ID. Keep raw adapter text out of Problem Details and structured logs. Do not reflect payloads, tokens, cursors, or stack traces.
- **Compatibility and quality.** Preserve signal-only compatibility and keep generator and generated builds warning-free. SignalR detail metadata is limited to 16 entries and 2,048 compact UTF-8 bytes. Configuration may only lower these Contracts ceilings. Log opaque metadata keys and values only at Debug or below. NFR12 requires inventory-backed compatibility evidence for API and wire changes. Deprecation documents replacement and migration. Incompatible removal requires an approved breaking-change proposal and SemVer-major release.

## Technical Decisions

- **Identity (AD-17, AD-32).** One Contracts declaration supplies each command's grammar, with declaration digests propagated to the route catalog and validated against drift. V2 is a canonical round-trip uppercase ULID. Explicitly declared legacy v1 accepts 1–128 ASCII alphanumeric or interior-hyphen characters, preserved byte-for-byte. Propagate bounded `X-Correlation-ID` for diagnostics, independent of status identity and W3C tracing.
- **Freshness (AD-8, AD-14, AD-15).** Only persisted projection-backed routes can assert authoritative freshness. Unknown provenance stays `Unknown`. `ProjectionVersion` is an opaque scoped equality token. Signals are unordered, at-least-once hints. Direct notification is the production-eligible default. PubSub requires resource-bound provenance, and the scoped Redis exception confers no production or multi-replica freshness claim.
- **Sidecar trust (AD-18).** The platform's innermost outbound handler replaces routing, API-token, and workload-assertion headers rather than appending to caller values.
- **Verification (AD-12).** Where proving persisted behavior, read through the owning Dapr state/actor path. Record exact commands, counts, commit SHA and CI links in the story. Completion uses standard GitHub PR review, exact-commit green CI, and explicit maintainer approval/merge.

## UX & Interaction Patterns

- Present accepted, evidence-pending, projection-confirmed, and failed states distinctly. Only authoritative typed projection evidence confirms current state or enables high-impact actions. Reconnect or rejoin must refresh it. Use localized, support-safe, non-color-only indicators and inherit FrontComposer and Fluent UI V5 styling.

## Cross-Story Dependencies

- Story 2.15 closed generated link identity after Story 2.9's absolute-or-absent policy. Story 2.20 closes direct gateway GET identity, with public-surface impact classified under NFR12 and coordinated with Story 3.18.
- Stories 2.18–2.19 build on Story 1.2's producer and routing contract and Story 2.11's provenance consumption boundary. Story 2.13 preserves Story 2.8's notification contract and coordinates its profile disposition with Story 3.17.
- Story 2.14 consumes Story 2.12 and accepted Story 5.12 catalog declarations without claiming Story 5.13 runtime activation. Story 5.2 retains Admin authorization/filter policy and Story 5.10 retains reserved-tenant provisioning rejection. Tenants-host changes remain under Tenants maintainer authority.
