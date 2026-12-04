---
ticket: 10
status: done
type: feature
v6_key: 4-10-digest-directory-rotation-and-key-retirement
---

# Digest Directory Rotation And Key Retirement

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** the digest-key provider starts
**When** configuration and secret material are resolved
**Then** exactly one active writer version and an ordered set of retained reader versions are validated through an injectable generation-bound key ring
**And** missing, duplicate, invalid, active-as-retired, unavailable, or unsupported versions fail readiness without exposing configuration secrets.

**Given** a trusted opaque key is presented
**When** protected aliases are derived
**Then** domain-separated HMAC-SHA-256 produces active and retained-reader tenant/key aliases with collision-verification tags, constant-time comparison, and buffer zeroing
**And** all retained reader identities are consulted through the tenant directory before any fresh active-version authority can be created.

**Given** no directory mapping exists for any safe retained alias
**When** a new admission identity is created
**Then** the directory atomically chooses one canonical active-version actor and records the aliases required for later lookup
**And** concurrent hosts cannot create independent old/new authorities for the same tenant/raw key.

**Given** an existing record must move to a new digest-key version
**When** promotion executes
**Then** the persisted, idempotent phases are prepare target, copy with exact protected state, target acknowledgement while non-executable, durable source redirect, atomic directory flip, and target activation
**And** the prior canonical actor remains authoritative until the flip, while a crash at any phase resumes or rolls back to exactly one safe authority.

**Given** active and retained key versions are served during a rolling deployment
**When** a host lacks compatible directory routing or observes incomplete promotion
**Then** readiness or admission fails closed rather than allowing split authority, a fresh miss, or execution through an unacknowledged target
**And** no version inference from process age, deployment order, or active-key preference bypasses directory state.

**Given** a partition digest matches but its verification tag does not
**When** directory or admission state is evaluated
**Then** a dedicated collision/corrupt outcome is returned before intent comparison or execution
**And** it cannot degrade to conflict, missing, migration, retry, or fresh authority creation.

**Given** digest-key retirement is requested
**When** references are inventoried
**Then** retirement is refused while the version is active or referenced by any live admission record, tombstone, directory alias, promotion, legacy-migration entry, tenant-deletion lifecycle, or legal hold
**And** it succeeds only after all authoritative references are durably absent and independently verified.

**Given** rotation/retirement evidence is reviewed
**When** current/previous versions, concurrent directory selection, interrupted promotion at every phase, collision, unavailable key, mixed-host incompatibility, refusal, later retirement, and leakage fixtures run
**Then** persisted directory/actor before-and-after state and bounded outcomes match the approved protocol
**And** raw keys, key bytes, and protected intent appear in no state, log, trace, metric, error, or evidence artifact.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR27 in the approved v6 planning sources.
- R9 — NFR7 in the approved v6 planning sources.
- R11 — NFR16 in the approved v6 planning sources.
