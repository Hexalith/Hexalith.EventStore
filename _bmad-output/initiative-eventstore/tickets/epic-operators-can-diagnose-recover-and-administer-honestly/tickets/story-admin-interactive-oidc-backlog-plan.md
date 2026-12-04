---
ticket: 16
status: done
type: feature
v6_key: 7-16-admin-interactive-oidc-backlog
---

# Admin Interactive OIDC Backlog

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** the IAM-1 artifact is reviewed
**When** future authentication flow scope is validated
**Then** it defines authorization-code with PKCE initiation, state/nonce and correlation protection, approved redirect and post-logout URIs, callback validation, code exchange, issuer/audience/signature/time validation, logout, session expiry, reauthentication, cancellation, and provider-unavailable outcomes
**And** it explicitly forbids ROPC, implicit flow, self-minted end-user tokens, tokens in URLs/logs/browser storage not approved by the threat model, and service identity masquerading as a human operator.

**Given** Admin.UI calls Admin.Server through the platform boundary
**When** identity propagation is specified
**Then** the artifact distinguishes browser session, attributable end-user access token, Admin.UI service identity, DAPR API token, and downstream service identity; defines which component may hold/forward each credential; and preserves the authenticated user/tenant/permission context required by Stories 7.2 and 7.3
**And** no forwarded caller header, UI role flag, service credential, or infrastructure scope can synthesize or broaden user authority.

**Given** claims differ across identity providers
**When** normalization and authorization are designed
**Then** the artifact consumes Story 7.2's canonical subject, tenant, permission, and role contract, defines missing/malformed/duplicate/conflicting claim handling, and requires current authorization on every protected route and mutation disposition
**And** login success alone grants no tenant, Admin role, resource visibility, or mutation permission.

**Given** an unauthenticated, expired, revoked, denied, wrong-tenant, consent-failed, callback-error, or provider-unavailable state occurs
**When** future Admin UX behavior is specified
**Then** the artifact defines accessible support-safe messaging, focus destination, bounded retry/reauthentication, preservation or clearing of safe route intent, session data disposal, and non-disclosing denial behavior
**And** it does not reveal tenant/resource existence, claim contents, tokens, authorization URLs containing sensitive data, provider exception bodies, or whether another identity would have access.

**Given** a state-mutating operation crosses authentication or token refresh boundaries
**When** audit and replay behavior is specified
**Then** the future design binds subject/session/tenant/permission, operation identity, token authentication time where policy requires it, intent, terminal disposition, and correlation without persisting raw tokens or unnecessary claims
**And** silent token renewal, browser retry, callback replay, or service restart cannot duplicate a mutation or detach it from the attributable user.

**Given** a future implementation story is proposed
**When** its readiness is assessed
**Then** it requires approved identity-provider/client-registration authority, threat model, credential/cookie storage policy, CSRF/XSS/open-redirect controls, key rotation and clock-skew rules, deployment secret contract, logout/revocation limitations, accessibility/localization design, migration/rollback, and host/browser/integration test plan
**And** this artifact, Story 7.16 completion, a development token provider, or current bearer authentication does not authorize production interactive OIDC.

**Given** Story 7.16 planning completion is asserted
**When** `_bmad-output/initiative-eventstore/backlog/iam-1-admin-oidc-login.md`, its metadata, source-story link, and sprint ledger are independently validated
**Then** scope, non-goals, dependencies, risks, identity/credential boundaries, decision owners/gates, UX states, validation expectations, and explicit no-runtime-authority statement are present and internally consistent, with `source_story: 7.16`
**And** artifact and ledger statuses no longer contradict one another, referenced requirements resolve, and no client registration, provider configuration, secret, callback, cookie, login UI, or deployed authentication behavior is created or changed.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR35 in the approved v6 planning sources.
