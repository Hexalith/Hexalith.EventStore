---
ticket: 9
status: done
type: feature
v6_key: 4-9-trusted-admission-contract-and-protected-identity
---

# Trusted Admission Contract And Protected Identity

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** authentication, current operation/tenant authorization, payload validation, and canonical domain validation succeed
**When** idempotency admission begins
**Then** exactly one registered server-trusted adapter supplies a versioned canonical-intent descriptor and fixed retention class from eagerly validated immutable metadata
**And** public JSON, headers, extensions, or callers cannot select or override adapter, operation, descriptor version, canonical bytes, policy, tier, digest, partition, actor, fence, state, or expiry authority.

**Given** adapter-controlled intent is encoded
**When** operation, canonical target, semantic payload/options, policy version, delegated task scope, and behavior-affecting credential scope are serialized
**Then** encoding is versioned, length-prefixed, type-tagged, ordinal, duplicate-property rejecting, schema-normalized, and bounded both per field and as a complete byte sequence
**And** transport correlation, bearer/provider tokens, clocks, traces, delivery attempts, retry metadata, and other non-semantic values cannot change intent identity.

**Given** a caller supplies an opaque idempotency key
**When** request validation and gateway mediation run
**Then** the unchanged key reaches only the trusted admission boundary, accepts/rejects exact UTF-8 byte bounds including the 4,096-byte limit, and remains distinct from ULID-safe `MessageId`, aggregate identity, correlation, and causation
**And** no generated downstream identity or public descriptor substitutes for it.

**Given** admission identity is derived
**When** tenant, key, collision, and canonical-intent material are processed
**Then** versioned domain-separated HMAC-SHA-256 derivations produce the tenant/key partition digest, collision-verification tag, and protected intent digest using the approved key version
**And** comparisons are constant-time and temporary secret/plaintext buffers are zeroed when no longer required.

**Given** one tenant reuses a raw key across another operation, aggregate, target, delegated scope, or behavior-affecting credential scope
**When** the trusted descriptors are compared
**Then** the protected actor identity still finds the same tenant/key authority and the changed intent produces a conflict rather than fresh execution
**And** the same raw key in another managed tenant remains cryptographically and durably isolated.

**Given** protected values pass through persistence and diagnostics
**When** state, status, archives, indexes, downstream envelopes, logs, traces, metrics, exceptions, Problem Details, and evidence are scanned using real sentinel keys and intent values
**Then** raw keys and canonical intent appear nowhere outside the bounded trusted processing boundary
**And** tests injecting only precomputed digests cannot satisfy the no-leak proof.

**Given** any adapter, operation, descriptor version, policy, key material, canonical input, authorization, or configuration is unknown, invalid, unavailable, oversized, or mutable
**When** admission is requested
**Then** it fails closed before admission-state access or downstream execution with a stable support-safe outcome
**And** no key is consumed, authority inferred, or protected detail disclosed.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR27 in the approved v6 planning sources.
- R9 — NFR7 in the approved v6 planning sources.
- R11 — NFR16 in the approved v6 planning sources.
