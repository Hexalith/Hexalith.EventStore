---
ticket: 18
status: done
type: feature
v6_key: 7-18-rest-generator-hardening-backlog
---

# REST Generator Hardening Backlog

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** the REST-GEN-HARDENING artifact is reviewed
**When** source evidence and current architecture are reconciled
**Then** it retains scope, non-goals, dependencies, risks, validation expectations, source-story/deferred-work links, resolved-first-wave evidence, and a closed inventory of remaining hardening items
**And** every path, story, diagnostic id, architecture reference, and policy statement resolves to current repository authority rather than a superseded review note or open decision.

**Given** first-wave hardening is already implemented
**When** the backlog is updated
**Then** unsupported contract-shape diagnostics, case-insensitive duplicate JSON-name handling, invalid binding diagnostics, route-template constraint parsing, referenced-contract incrementality, API-scope filtering, authorization, and generated error-semantic fixes remain identified as closed with their evidence references
**And** they are not duplicated into the remaining-work inventory, relabeled unimplemented, weakened, or used to claim that later items are also complete.

**Given** second-wave items S1–S6 remain
**When** their planning rows are validated
**Then** each records stable id, exact gap, affected contract, target source artifact/member, target test artifact/tier, dependency, risk, intended policy, completion evidence, owner, lifecycle, and relationship to existing behavior
**And** the inventory explicitly covers the canonical command request-size limit, command-status `Location`, support-safe query errors, allowlisted domain-rejection extensions, invalid tenant-source behavior, and runtime/generator binding-validation parity.

**Given** S2 is reconciled with adopted AD-17
**When** its intended policy is read
**Then** a generated command action may emit `Location` only for successful `202`, as an absolute gateway-authoritative configured command-status URI, and omits it when the target is absent or invalid; a dedicated external API host exposes no competing status authority
**And** the artifact no longer calls that policy undecided or permits the historic hard-coded relative `/api/v1/commands/status/{id}` behavior.

**Given** future diagnostics or generated output change
**When** an implementation story is proposed
**Then** its gate requires stable diagnostic ids/messages/locations, source and referenced-contract cases, deterministic incremental-generator behavior, compile-and-exercise output tests, route/body/tenant negatives, authorization, request ceiling, cursor/ETag behavior, safe ProblemDetails, and source/package compatibility
**And** source-string snapshots or endpoint status alone cannot prove runtime authorization, gateway routing, persisted command outcome, or support-safe failure behavior where a higher-tier boundary applies.

**Given** generated-host boundaries are reviewed
**When** remaining work is decomposed
**Then** each implementation unit preserves dedicated external API host ownership, the gateway policy edge, typed shared contracts, no local persistence/handler bypass, and no generated controller in Admin.UI or another interactive UI host
**And** generator convenience cannot introduce a competing command-status endpoint, decode opaque cursors/ETags, expose raw exception text, trust route/body tenant mismatch, or drop approved safe rejection metadata silently.

**Given** a listed item is implemented, rejected, superseded, or split later
**When** its lifecycle changes
**Then** the artifact records the approving story/decision, exact code/tests/evidence, residual scope, compatibility effect, and disposition of its original row while preserving audit history
**And** completion is not inferred from a related epic, diagnostic with a similar name, green mock test, or removal of the backlog text.

**Given** Story 7.18 planning completion is asserted
**When** `_bmad-output/initiative-eventstore/backlog/rest-generator-hardening.md`, metadata, S1–S6 matrix, linked evidence, AD-17 reconciliation, source-story link, and sprint ledger are independently validated
**Then** resolved and open work are unambiguous, all remaining items have named implementation/test destinations and authority, and `source_story: 7.18` is internally consistent
**And** artifact and ledger statuses no longer contradict one another, no completed fix is reopened, and no generator, contract, host, package, route, or runtime behavior is changed by this planning story.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR35 in the approved v6 planning sources.
