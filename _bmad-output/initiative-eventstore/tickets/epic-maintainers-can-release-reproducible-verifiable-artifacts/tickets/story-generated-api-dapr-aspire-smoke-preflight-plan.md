---
created: 2026-07-15
story_id: '3.10'
story_key: 3-10-generated-api-dapr-aspire-smoke-preflight
status: done
supersedes: 3-8-generated-api-dapr-aspire-smoke-preflight.md
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 10
type: feature
v6_key: 3-10-generated-api-dapr-aspire-smoke-preflight
---

# Story 3.10: Generated API DAPR/Aspire Smoke Preflight

Status: done

## Reissue Decision

This is the active identity for completed historical Story 3.8. Its implementation,
commands, live-topology results, and review record remain in the superseded file.

## Strengthened Evidence Rule

The preflight remains read-only by default, classifies environment/topology/sidecar failures
separately from product failures, discovers Sample/EventStore/Redis and optional Tenants
resources, and emits support-safe diagnostics. Any successful generated-API smoke evidence
must include both a persisted event and persisted read-model/query-state read-back. HTTP
status, ETag/`304`, process health, or mock state alone cannot close the state-evidence gate.
This clarification does not reopen the completed tooling implementation.


## Migrated epic acceptance criteria

**Given** the preflight runs with no start flags
**When** it checks a developer environment
**Then** it performs read-only Docker, Aspire CLI, DAPR CLI/runtime, `daprd`, placement, scheduler, topology, and endpoint probes without starting processes or containers
**And** any mode that starts control-plane or Aspire resources requires an explicit flag and reports the exact bounded command.

**Given** a required prerequisite is missing, unhealthy, disconnected, denied, or unreachable
**When** classification executes
**Then** it emits a support-safe `blocked-environment` result and minimal documented next action before product smoke begins
**And** a later timeout, HTTP failure, or higher numeric exit code cannot overwrite that root classification.

**Given** a live Aspire topology exists
**When** `aspire describe` output is parsed
**Then** EventStore, Sample domain, generated Sample API, Redis/statestore, and their DAPR sidecars are discovered by display name and published endpoints, with optional Tenants reported only when present
**And** local HTTP is preferred, an HTTPS-only or endpoint-less required host follows the documented fail-closed policy, and private addresses are not disclosed.

**Given** EventStore or generated-API sidecar metadata is available
**When** diagnostics inspect it
**Then** app ID, local DAPR endpoint/port, metadata availability, actor `hostReady`, placement connectivity, scheduler state, health, and access denial are classified distinctly
**And** DAPR API tokens, bearer tokens, JWTs, connection strings, raw metadata, payloads, or stack traces are never printed.

**Given** `--sample-api-smoke` is explicitly requested in approved local dev-auth mode
**When** the generated command and query routes execute
**Then** the command returns `202` with its valid `Location`/`Retry-After` contract, the query returns `200` with ETag, and revalidation returns `304`
**And** unreachable/auth/control-plane failures remain environment classifications while a healthy missing/broken generated route is a product failure.

**Given** a generated-API smoke seeks a successful evidence verdict
**When** state evidence is read
**Then** it proves both the persisted event and the corresponding persisted read-model/query-state end result through bounded production-path read-back
**And** missing, unreadable, stale-presence-only, or partial evidence returns `state-evidence-unavailable` or the distinct state-evidence failure instead of success.

**Given** human or JSON output is emitted
**When** external tool text enters the report
**Then** categories include `environment`, `aspire`, `dapr`, `generated-api`, `state-evidence`, and `next-action`, with distinct exits for success, blocked environment, topology absence, product failure, and state-evidence failure
**And** centralized redaction preserves safe scheme/context while removing secrets, compact JWTs, non-local identities, emails, concrete tenant/user IDs, private addresses, and raw traces.

**Given** Story 3.10 validation runs
**When** Bash syntax/tests, redaction/classification tests, Testing.Integration, AppHost regression, Release build, blocked-environment mutation, and an available live topology execute
**Then** argument parsing, exit precedence, temp cleanup, support-safe diagnostics, endpoint discovery, sidecar readiness, generated API behavior, and required persisted evidence pass without solution-level `dotnet test`
**And** exact environment blockers are retained when the live gate cannot run.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R3 — FR17 in the approved v6 planning sources.
- R11 — FR34 in the approved v6 planning sources.
- R13 — NFR1 in the approved v6 planning sources.
- R14 — NFR2 in the approved v6 planning sources.
- R20 — NFR15 in the approved v6 planning sources.
- R21 — NFR16 in the approved v6 planning sources.
