---
ticket: 9
status: done
type: feature
v6_key: 2-9-generated-command-status-location-policy
---

# Generated Command-Status Location Policy

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** a host configures a valid absolute HTTP(S) gateway status base
**When** a generated command action returns `202 Accepted`
**Then** `ICommandStatusLocationBuilder` emits `{gatewayStatusBase}/api/v1/commands/status/{escapedStatusKey}` using request-time configuration
**And** the status key is read once from the single tracking field on `SubmitCommandResponse`, with no assumption that `CorrelationId` equals `MessageId`.

**Given** no valid gateway status base is configured
**When** a generated command action returns `202 Accepted`
**Then** it emits the documented `Retry-After`, preserves the response tracking key, and omits `Location`
**And** it never emits a relative `/api/v1/commands/status/...` URI.

**Given** status-base configuration is relative, uses a non-HTTP(S) scheme, contains user information, query, or fragment, or otherwise cannot form the approved authority
**When** configuration or request-time resolution occurs
**Then** public configuration rejects the invalid value support-safely and direct invalid option state fails closed without a dangling `Location`
**And** an unconfigured default builder remains resolvable for every gateway-client host.

**Given** a generated command fails at the gateway
**When** problem mapping executes
**Then** no `Location` header is emitted and the existing bounded error and retry policy is preserved
**And** status-location composition never converts failure into acceptance.

**Given** a controller contains command actions or query actions only
**When** generator source is emitted
**Then** `ICommandStatusLocationBuilder` is injected only for controllers that emit a command action, while query-only controllers keep their existing constructor surface
**And** reserved generated identifiers and warnings-as-errors prevent ambiguous or unread generated code.

**Given** the generated controller and Sample external API host are tested
**When** configured, unconfigured, failure, malformed-base, query-only, and compiled-runtime cases execute
**Then** absolute-when-configured, absent-when-unconfigured, and never-relative behavior passes across Client, generator, and Sample suites
**And** the Story 2.2 and 2.3 command-status-location deferred entries are recorded resolved without closing unrelated generator backlog.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R3 — FR12 in the approved v6 planning sources.
- R10 — FR27 in the approved v6 planning sources.
- R22 — NFR13 in the approved v6 planning sources.
